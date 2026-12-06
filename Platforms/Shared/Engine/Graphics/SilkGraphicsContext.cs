using Silk.NET.OpenGLES;
using Silk.NET.Windowing;

namespace Engine.Graphics;

sealed class SilkGraphicsContext(IView view) : IGraphicsContext {
    public GL Api { get; } = GL.GetApi(view);

    public bool SupportsDebugOutput => true;

    public void Present() => view.SwapBuffers();

    public void SetSwapInterval(int interval) => view.GLContext?.SwapInterval(interval);

    public void Dispose() => Api.Dispose();
}
