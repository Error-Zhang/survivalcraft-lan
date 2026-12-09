namespace Engine;

/// <summary>
/// 描述窗口逻辑尺寸和实际帧缓冲尺寸之间的关系。
/// </summary>
public readonly record struct WindowMetrics(Point2 LogicalSize, Point2 FramebufferSize) {
    public Vector2 Scale => new(
        LogicalSize.X > 0 ? (float)FramebufferSize.X / LogicalSize.X : 1f,
        LogicalSize.Y > 0 ? (float)FramebufferSize.Y / LogicalSize.Y : 1f
    );

    public float ApproximateDpi {
        get {
            const float logicalDpi = 96f;
            Vector2 scale = Scale;
            float x = scale.X > 0f ? scale.X : scale.Y;
            float y = scale.Y > 0f ? scale.Y : scale.X;
            return Math.Clamp(logicalDpi * (x + y) * 0.5f, logicalDpi, 800f);
        }
    }
}
