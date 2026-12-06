using Engine.Browser;

namespace Engine.Graphics;

public static class BrowserGraphicsContext {
    public static IGraphicsContext Create() => EglGraphicsContext.CreateWindow(
        0,
        manualPresentation: false,
        supportsDebugOutput: false,
        configureBindings: TrampolineFuncs.ApplyWorkaroundFixingInvocations);
}
