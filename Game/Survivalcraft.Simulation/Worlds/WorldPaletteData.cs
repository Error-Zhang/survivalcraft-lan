using Engine;

namespace Survivalcraft.Simulation;

/// <summary>
/// 保存世界调色板的纯数据，不依赖本地化和存档格式。
/// </summary>
public class WorldPaletteData
{
    public const int MaxColors = 16;
    public const int MaxNameLength = 16;

    // 存档使用空字符串表示默认颜色，因此默认值必须保持稳定。
    public static readonly Color[] DefaultColors =
    [
        new(255, 255, 255),
        new(181, 255, 255),
        new(255, 181, 255),
        new(160, 181, 255),
        new(255, 240, 160),
        new(181, 255, 181),
        new(255, 181, 160),
        new(181, 181, 181),
        new(112, 112, 112),
        new(32, 112, 112),
        new(112, 32, 112),
        new(26, 52, 128),
        new(87, 54, 31),
        new(24, 116, 24),
        new(136, 32, 32),
        new(24, 24, 24)
    ];

    public WorldPaletteData()
    {
        Colors = DefaultColors.ToArray();
        Names = new string[MaxColors];
    }

    public Color[] Colors { get; set; }

    public string[] Names { get; set; }

    public static bool VerifyColorName(string name)
    {
        if (name.Length is < 1 or > MaxNameLength)
        {
            return false;
        }

        return name.All(character => char.IsLetterOrDigit(character) || character is '-' or ' ');
    }
}
