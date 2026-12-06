using System.Runtime.CompilerServices;
using Silk.NET.OpenGLES;

namespace Engine.Graphics;

static class GraphicsBuffer {
    internal static int GetByteCapacity(int count, int stride) {
        if (count <= 0 || stride <= 0 || count > int.MaxValue / stride) {
            throw new ArgumentOutOfRangeException(nameof(count), "Buffer byte capacity must be positive and fit in Int32.");
        }
        return count * stride;
    }

    internal static ReadOnlySpan<T> GetSource<T>(T[] source, int start, int count) {
        ArgumentNullException.ThrowIfNull(source);
        if ((uint)start > (uint)source.Length || (uint)count > (uint)(source.Length - start)) {
            throw new ArgumentException("Range is out of source bounds.");
        }
        return source.AsSpan(start, count);
    }

    internal static int GetByteOffset(int start, int stride, long byteCount, int capacity) {
        long offset = (long)start * stride;
        if (start < 0 || offset > capacity || byteCount > capacity - offset) {
            throw new ArgumentException("Range is out of target bounds.");
        }
        return (int)offset;
    }

    internal static unsafe int Allocate(BufferTargetARB target, int capacity, BufferUsageARB usage) {
        int handle = unchecked((int)GLWrapper.GL.GenBuffer());
        if (handle == 0) {
            throw new InvalidOperationException("OpenGL did not allocate a buffer.");
        }
        try {
            GLWrapper.BindBuffer(target, handle);
            GLWrapper.GL.BufferData(target, (nuint)capacity, null, usage);
            return handle;
        }
        catch {
            GLWrapper.DeleteBuffer(target, handle);
            throw;
        }
    }

    internal static void Release(BufferTargetARB target, ref int handle) {
        if (handle != 0) {
            GLWrapper.DeleteBuffer(target, handle);
            handle = 0;
        }
    }

    internal static unsafe void Upload<T>(BufferTargetARB target, int handle, int offset, ReadOnlySpan<T> data) where T : unmanaged {
        if (data.IsEmpty) {
            return;
        }
        if (handle == 0) {
            throw new InvalidOperationException("The graphics buffer is not allocated.");
        }
        GLWrapper.BindBuffer(target, handle);
        fixed (T* pointer = data) {
            GLWrapper.GL.BufferSubData(target, offset, (nuint)data.Length * (nuint)Unsafe.SizeOf<T>(), pointer);
        }
    }
}
