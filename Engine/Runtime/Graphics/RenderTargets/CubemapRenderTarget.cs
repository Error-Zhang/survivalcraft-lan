using Engine.Media;
using Silk.NET.OpenGLES;

namespace Engine.Graphics;

public class CubemapRenderTarget : CubemapTexture {
    int m_frameBuffer;
    uint m_depthBuffer;
    int m_depthSize;
    int m_attachedFace = -1;
    int m_attachedMip = -1;

    public DepthFormat DepthFormat { get; }

    public CubemapRenderTarget(int size, int mipLevelsCount, ColorFormat colorFormat, DepthFormat depthFormat)
        : base(size, mipLevelsCount, colorFormat) {
        DepthFormat = depthFormat;
        try {
            AllocateRenderTarget();
        }
        catch {
            DeleteRenderTarget();
            base.Dispose();
            throw;
        }
    }

    public override void Dispose() {
        DeleteRenderTarget();
        base.Dispose();
    }

    void AllocateRenderTarget() {
        GLWrapper.GL.GenFramebuffers(1, out uint frameBuffer);
        if (frameBuffer == 0) {
            throw new InvalidOperationException("OpenGL did not allocate a cubemap framebuffer.");
        }
        m_frameBuffer = unchecked((int)frameBuffer);
        AttachFace(0, 0, Size);
    }

    void DeleteRenderTarget() {
        if (m_frameBuffer != 0) {
            GLWrapper.DeleteFramebuffer(m_frameBuffer);
            m_frameBuffer = 0;
        }
        if (m_depthBuffer != 0) {
            GLWrapper.GL.DeleteRenderbuffers(1, in m_depthBuffer);
            m_depthBuffer = 0;
        }
        m_depthSize = 0;
        m_attachedFace = -1;
        m_attachedMip = -1;
    }

    public void BindFace(int face, int mipLevel = 0) {
        int mipSize = VerifyFace(face, mipLevel);
        AttachFace(face, mipLevel, mipSize);
    }

    void AttachFace(int face, int mipLevel, int mipSize) {
        GLWrapper.BindFramebuffer(m_frameBuffer);
        if (face == m_attachedFace && mipLevel == m_attachedMip) {
            return;
        }
        // 切换面或 mip 失败后，重试必须重新绑定附件。
        m_attachedFace = -1;
        m_attachedMip = -1;
        GLWrapper.GL.FramebufferTexture2D(
            FramebufferTarget.Framebuffer,
            FramebufferAttachment.ColorAttachment0,
            TextureTarget.TextureCubeMapPositiveX + face,
            unchecked((uint)m_texture),
            mipLevel
        );
        if (DepthFormat != DepthFormat.None && m_depthSize != mipSize) {
            m_depthSize = 0;
            ResizeDepthBuffer(mipSize);
        }
        GLEnum status = GLWrapper.GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != GLEnum.FramebufferComplete) {
            throw new InvalidOperationException($"Error attaching cubemap face {face} at mip {mipLevel} ({status}).");
        }
        if (m_depthBuffer != 0) {
            m_depthSize = mipSize;
        }
        m_attachedFace = face;
        m_attachedMip = mipLevel;
    }

    void ResizeDepthBuffer(int mipSize) {
        InternalFormat format = GLWrapper.TranslateDepthFormat(DepthFormat);
        if (m_depthBuffer == 0) {
            GLWrapper.GL.GenRenderbuffers(1, out m_depthBuffer);
            if (m_depthBuffer == 0) {
                throw new InvalidOperationException("OpenGL did not allocate a cubemap depth buffer.");
            }
        }
        GLWrapper.GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, m_depthBuffer);
        GLWrapper.GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, format, (uint)mipSize, (uint)mipSize);
        GLWrapper.GL.FramebufferRenderbuffer(
            FramebufferTarget.Framebuffer,
            format == InternalFormat.Depth24Stencil8 ? FramebufferAttachment.DepthStencilAttachment : FramebufferAttachment.DepthAttachment,
            RenderbufferTarget.Renderbuffer,
            m_depthBuffer
        );
    }

    public void SetViewport(int mipLevel = 0) {
        int mipSize = VerifyMipLevel(mipLevel);
        GLWrapper.GL.Viewport(0, 0, (uint)mipSize, (uint)mipSize);
        GLWrapper.m_viewport = null;
    }

    public Image GetData(int face, int mipLevel = 0) {
        int mipSize = VerifyFace(face, mipLevel);
        if (ColorFormat is ColorFormat.Rgba16f or ColorFormat.RGBA32f) {
            throw new InvalidOperationException("Cubemap images require a normalized fixed-point target.");
        }
        AttachFace(face, mipLevel, mipSize);
        return ColorReadback.ReadImage(new Rectangle(0, 0, mipSize, mipSize));
    }

    // 定点目标按 RGBA8 返回，浮点目标按每通道 32 位浮点数返回。
    public void GetData<T>(int face, T[] target, int targetStartIndex = 0, int mipLevel = 0) where T : unmanaged {
        int mipSize = VerifyFace(face, mipLevel);
        Rectangle rectangle = new(0, 0, mipSize, mipSize);
        PixelType pixelType = ColorFormat is ColorFormat.Rgba16f or ColorFormat.RGBA32f ? PixelType.Float : PixelType.UnsignedByte;
        Span<T> destination = ColorReadback.GetDestination(target, targetStartIndex, rectangle, pixelType);
        AttachFace(face, mipLevel, mipSize);
        ColorReadback.Read(destination, rectangle, pixelType);
    }

    int VerifyFace(int face, int mipLevel) {
        if ((uint)face >= 6) {
            throw new ArgumentOutOfRangeException(nameof(face));
        }
        return VerifyMipLevel(mipLevel);
    }

    int VerifyMipLevel(int mipLevel) {
        VerifyNotDisposed();
        if ((uint)mipLevel >= (uint)MipLevelsCount) {
            throw new ArgumentOutOfRangeException(nameof(mipLevel));
        }
        if (m_frameBuffer == 0) {
            throw new InvalidOperationException("The cubemap framebuffer is not allocated.");
        }
        return Size >> mipLevel;
    }

    public override int GetGpuMemoryUsage() => base.GetGpuMemoryUsage() + DepthFormat.GetSize() * m_depthSize * m_depthSize;

    public override void HandleDeviceLost() {
        DeleteRenderTarget();
        base.HandleDeviceLost();
    }

    public override void HandleDeviceReset() {
        if (m_isDisposed || m_frameBuffer != 0) {
            return;
        }
        try {
            base.HandleDeviceReset();
            AllocateRenderTarget();
        }
        catch {
            HandleDeviceLost();
            throw;
        }
    }
}
