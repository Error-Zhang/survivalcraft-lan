using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Silk.NET.OpenGLES;

namespace Engine.Graphics;

// 调用方提供与着色器 std140 布局完全匹配的非托管结构。
public class UniformBuffer<T> : GraphicsResource where T : unmanaged {
    int m_handle;
    T m_data;
    bool m_hasData;
    static readonly int s_size = Unsafe.SizeOf<T>();

    public int BindingPoint { get; }

    public UniformBuffer(int bindingPoint) : this(ValidateBindingPoint(bindingPoint)) { }

    UniformBuffer(uint bindingPoint) {
        BindingPoint = (int)bindingPoint;
        try {
            AllocateBuffer();
        }
        catch {
            base.Dispose();
            throw;
        }
    }

    static uint ValidateBindingPoint(int bindingPoint) {
        ArgumentOutOfRangeException.ThrowIfNegative(bindingPoint);
        return (uint)bindingPoint;
    }

    public void Update(ref T data) {
        VerifyNotDisposed();
        GraphicsBuffer.Upload<T>(BufferTargetARB.UniformBuffer, m_handle, 0, MemoryMarshal.CreateReadOnlySpan(ref data, 1));
        m_data = data;
        m_hasData = true;
    }

    public void BindToShader(uint programHandle, string blockName) {
        VerifyNotDisposed();
        uint blockIndex = GLWrapper.GL.GetUniformBlockIndex(programHandle, blockName);
        if (blockIndex != uint.MaxValue) {
            GLWrapper.GL.UniformBlockBinding(programHandle, blockIndex, (uint)BindingPoint);
        }
    }

    public override void HandleDeviceLost() => GraphicsBuffer.Release(BufferTargetARB.UniformBuffer, ref m_handle);

    public override void HandleDeviceReset() {
        if (!m_isDisposed && m_handle == 0) {
            AllocateBuffer();
        }
    }

    void AllocateBuffer() {
        m_handle = GraphicsBuffer.Allocate(BufferTargetARB.UniformBuffer, s_size, BufferUsageARB.DynamicDraw);
        try {
            GLWrapper.GL.BindBufferBase(BufferTargetARB.UniformBuffer, (uint)BindingPoint, unchecked((uint)m_handle));
            if (m_hasData) {
                GraphicsBuffer.Upload<T>(BufferTargetARB.UniformBuffer, m_handle, 0, MemoryMarshal.CreateReadOnlySpan(ref m_data, 1));
            }
        }
        catch {
            GraphicsBuffer.Release(BufferTargetARB.UniformBuffer, ref m_handle);
            throw;
        }
    }

    public override void Dispose() {
        GraphicsBuffer.Release(BufferTargetARB.UniformBuffer, ref m_handle);
        base.Dispose();
    }

    public override int GetGpuMemoryUsage() => s_size;
}
