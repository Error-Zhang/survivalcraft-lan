namespace Engine.Graphics;

public static partial class Display {
    // PBuffer 只在独立无头渲染中初始化。
    public static void InitializeHeadless(int width = 256, int height = 256) {
        GLWrapper.InitializeHeadless(width, height);
        GLWrapper.InitializeCache();
        BackbufferSize = new Point2(width, height);
        Viewport = new Viewport(0, 0, width, height);
        ScissorRectangle = new Rectangle(0, 0, width, height);
    }
}
