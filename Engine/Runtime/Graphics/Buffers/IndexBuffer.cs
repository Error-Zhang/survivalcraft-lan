using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Silk.NET.OpenGLES;

namespace Engine.Graphics;

public class IndexBuffer : GraphicsResource {
    const int StackConversionElements = 256;
    readonly int m_capacity;
    readonly int m_stride;
    readonly bool m_gpuBacked;
    internal int m_buffer;

    public IndexFormat IndexFormat { get; }
    public int IndicesCount { get; }
    public object Tag { get; set; }
    public string DebugName { get; set; } = string.Empty;

    // 模组可显式要求使用 32 位索引。
    public static bool ForceThirtyTwoBits { get; set; }

    public static IndexFormat FormatForVertexCount(int vertexCount) => ForceThirtyTwoBits || vertexCount > ushort.MaxValue
        ? IndexFormat.ThirtyTwoBits
        : IndexFormat.SixteenBits;

    public IndexBuffer(IndexFormat indexFormat, int indicesCount)
        : this(indexFormat, indicesCount, allocateGpuBuffer: true) { }

    internal IndexBuffer(IndexFormat indexFormat, int indicesCount, bool allocateGpuBuffer)
        : this(indexFormat, indicesCount, GetCapacity(indexFormat, indicesCount), allocateGpuBuffer) { }

    IndexBuffer(IndexFormat indexFormat, int indicesCount, int capacity, bool allocateGpuBuffer)
        : base(registerForDeviceEvents: allocateGpuBuffer) {
        IndexFormat = indexFormat;
        IndicesCount = indicesCount;
        m_capacity = capacity;
        m_stride = indexFormat.GetSize();
        m_gpuBacked = allocateGpuBuffer;
        if (!allocateGpuBuffer) {
            return;
        }
        try {
            AllocateBuffer();
        }
        catch {
            base.Dispose();
            throw;
        }
    }

    static int GetCapacity(IndexFormat indexFormat, int indicesCount) =>
        GraphicsBuffer.GetByteCapacity(indicesCount, indexFormat.GetSize());

    public void SetData<T>(T[] source, int sourceStartIndex, int sourceCount, int targetStartIndex = 0) where T : unmanaged {
        VerifyNotDisposed();
        ReadOnlySpan<T> data = GraphicsBuffer.GetSource(source, sourceStartIndex, sourceCount);
        int inputStride = Unsafe.SizeOf<T>();
        bool direct = inputStride == m_stride || (inputStride == 1 && m_stride == sizeof(int));
        int offset = GraphicsBuffer.GetByteOffset(targetStartIndex, m_stride,
            (long)data.Length * (direct ? inputStride : m_stride), m_capacity);
        if (direct) {
            GraphicsBuffer.Upload(BufferTargetARB.ElementArrayBuffer, m_buffer, offset, data);
        }
        else if (m_stride == sizeof(ushort) && (typeof(T) == typeof(int) || typeof(T) == typeof(uint))) {
            NarrowIndices(MemoryMarshal.Cast<T, uint>(data), sourceStartIndex, offset);
        }
        else if (m_stride == sizeof(uint) && typeof(T) == typeof(ushort)) {
            WidenIndices(MemoryMarshal.Cast<T, ushort>(data), offset);
        }
        else {
            throw new InvalidOperationException($"Cannot upload an array of {typeof(T).Name} into a {IndexFormat} index buffer.");
        }
    }

    void NarrowIndices(ReadOnlySpan<uint> source, int sourceStartIndex, int offset) {
        ushort[] rented = null;
        Span<ushort> converted = source.Length <= StackConversionElements
            ? stackalloc ushort[source.Length]
            : (rented = ArrayPool<ushort>.Shared.Rent(source.Length)).AsSpan(0, source.Length);
        try {
            // 有符号负数按无符号读取后同样超限。全部检查通过后再上传。
            for (int i = 0; i < source.Length; i++) {
                uint index = source[i];
                if (index > ushort.MaxValue) {
                    throw new OverflowException($"Index at position {sourceStartIndex + i} does not fit in a 16-bit index buffer.");
                }
                converted[i] = (ushort)index;
            }
            GraphicsBuffer.Upload<ushort>(BufferTargetARB.ElementArrayBuffer, m_buffer, offset, converted);
        }
        finally {
            if (rented != null) {
                ArrayPool<ushort>.Shared.Return(rented);
            }
        }
    }

    void WidenIndices(ReadOnlySpan<ushort> source, int offset) {
        uint[] rented = null;
        Span<uint> converted = source.Length <= StackConversionElements
            ? stackalloc uint[source.Length]
            : (rented = ArrayPool<uint>.Shared.Rent(source.Length)).AsSpan(0, source.Length);
        try {
            for (int i = 0; i < source.Length; i++) {
                converted[i] = source[i];
            }
            GraphicsBuffer.Upload<uint>(BufferTargetARB.ElementArrayBuffer, m_buffer, offset, converted);
        }
        finally {
            if (rented != null) {
                ArrayPool<uint>.Shared.Return(rented);
            }
        }
    }

    public override void HandleDeviceLost() => GraphicsBuffer.Release(BufferTargetARB.ElementArrayBuffer, ref m_buffer);

    public override void HandleDeviceReset() {
        if (m_gpuBacked && !m_isDisposed && m_buffer == 0) {
            AllocateBuffer();
        }
    }

    void AllocateBuffer() =>
        m_buffer = GraphicsBuffer.Allocate(BufferTargetARB.ElementArrayBuffer, m_capacity, BufferUsageARB.StaticDraw);

    public override void Dispose() {
        GraphicsBuffer.Release(BufferTargetARB.ElementArrayBuffer, ref m_buffer);
        base.Dispose();
    }

    public override int GetGpuMemoryUsage() => m_gpuBacked ? m_capacity : 0;
}
