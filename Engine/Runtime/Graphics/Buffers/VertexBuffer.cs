using System.Runtime.CompilerServices;
using Silk.NET.OpenGLES;

namespace Engine.Graphics;

public class VertexBuffer : GraphicsResource {
    internal int m_buffer;
    readonly int m_capacity;
    readonly int m_vertexStride;
    readonly bool m_gpuBacked;

    public VertexDeclaration VertexDeclaration { get; }
    public int VerticesCount { get; }
    public object Tag { get; set; }
    public string DebugName { get; set; } = string.Empty;

    public VertexBuffer(VertexDeclaration declaration, int verticesCount)
        : this(declaration, verticesCount, allocateGpuBuffer: true) { }

    internal VertexBuffer(VertexDeclaration declaration, int verticesCount, bool allocateGpuBuffer)
        : this(declaration, verticesCount, GetCapacity(declaration, verticesCount), allocateGpuBuffer) { }

    VertexBuffer(VertexDeclaration declaration, int verticesCount, int capacity, bool allocateGpuBuffer)
        : base(registerForDeviceEvents: allocateGpuBuffer) {
        VertexDeclaration = declaration;
        VerticesCount = verticesCount;
        m_capacity = capacity;
        m_vertexStride = declaration.VertexStride;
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

    static int GetCapacity(VertexDeclaration declaration, int verticesCount) {
        ArgumentNullException.ThrowIfNull(declaration);
        return GraphicsBuffer.GetByteCapacity(verticesCount, declaration.VertexStride);
    }

    public void SetData<T>(T[] source, int sourceStartIndex, int sourceCount, int targetStartIndex = 0) where T : unmanaged {
        VerifyNotDisposed();
        ReadOnlySpan<T> data = GraphicsBuffer.GetSource(source, sourceStartIndex, sourceCount);
        int offset = GetUploadOffset<T>(data.Length, targetStartIndex);
        GraphicsBuffer.Upload(BufferTargetARB.ArrayBuffer, m_buffer, offset, data);
    }

    public void VerifyParametersSetData<T>(T[] source, int sourceStartIndex, int sourceCount, int targetStartIndex = 0)
        where T : unmanaged {
        VerifyNotDisposed();
        ReadOnlySpan<T> data = GraphicsBuffer.GetSource(source, sourceStartIndex, sourceCount);
        GetUploadOffset<T>(data.Length, targetStartIndex);
    }

    int GetUploadOffset<T>(int count, int targetStartIndex) where T : unmanaged =>
        GraphicsBuffer.GetByteOffset(targetStartIndex, m_vertexStride, (long)count * Unsafe.SizeOf<T>(), m_capacity);

    public override void HandleDeviceLost() => GraphicsBuffer.Release(BufferTargetARB.ArrayBuffer, ref m_buffer);

    public override void HandleDeviceReset() {
        if (m_gpuBacked && !m_isDisposed && m_buffer == 0) {
            AllocateBuffer();
        }
    }

    void AllocateBuffer() =>
        m_buffer = GraphicsBuffer.Allocate(BufferTargetARB.ArrayBuffer, m_capacity, BufferUsageARB.StaticDraw);

    public override void Dispose() {
        GraphicsBuffer.Release(BufferTargetARB.ArrayBuffer, ref m_buffer);
        base.Dispose();
    }

    public override int GetGpuMemoryUsage() => m_gpuBacked ? m_capacity : 0;
}
