namespace Engine.Graphics;

public static class WindowsHeadlessDisplay {
    // PBuffer 只在独立无头渲染中初始化。
    public static void Initialize(int width = 256, int height = 256) =>
        Display.Initialize(() => EglGraphicsContext.CreateHeadless(width, height), new Point2(width, height));
}
