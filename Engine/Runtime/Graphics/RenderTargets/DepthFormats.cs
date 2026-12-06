namespace Engine.Graphics;

public static class DepthFormats {
    public static int GetSize(this DepthFormat format) => format switch {
        DepthFormat.None => 0,
        DepthFormat.Depth16 => 2,
        DepthFormat.Depth24Stencil8 => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };
}
