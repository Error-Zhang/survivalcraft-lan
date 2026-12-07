namespace Engine;

public readonly record struct WindowMetrics(Point2 LogicalSize, Point2 FramebufferSize) {
    public Vector2 Scale => new(
        LogicalSize.X > 0 ? (float)FramebufferSize.X / LogicalSize.X : 1f,
        LogicalSize.Y > 0 ? (float)FramebufferSize.Y / LogicalSize.Y : 1f
    );
}