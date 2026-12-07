using Silk.NET.OpenGLES;

namespace Engine.Graphics;

public interface IGraphicsContext : IDisposable {
    GL Api { get; }

    int DefaultFramebuffer => 0;

    int DefaultRenderbuffer => 0;

    bool SupportsDebugOutput => false;

    bool SupportsTextureLodParameters => true;

    bool RequiresPackedDepthStencilExtension => false;

    void Present();

    void SetSwapInterval(int interval) { }
}
