namespace Engine.Graphics;

public static partial class Display {
    // PBuffer 只在独立无头渲染中初始化。
    public static void InitializeHeadless(int width = 256, int height = 256) =>
        Initialize(() => EglGraphicsContext.CreateHeadless(width, height), new Point2(width, height));
}
