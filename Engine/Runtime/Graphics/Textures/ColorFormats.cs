namespace Engine.Graphics;

public static class ColorFormats {
    public static int GetSize(this ColorFormat format) => format switch {
        ColorFormat.Rgba8888 or ColorFormat.Rgba8888Srgb or ColorFormat.R32f => 4,
        ColorFormat.Rgb565 or ColorFormat.Rgba5551 => 2,
        ColorFormat.R8 => 1,
        ColorFormat.RG32f or ColorFormat.Rgba16f => 8,
        ColorFormat.RGBA32f => 16,
        // 压缩纹理的实际大小由 ASTC 块大小和块数决定。
        ColorFormat.LinearLDR or ColorFormat.SrgbLDR => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };
}
