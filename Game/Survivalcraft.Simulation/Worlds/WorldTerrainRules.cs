using Engine;

namespace Survivalcraft.Simulation;

/// <summary>
/// 描述世界地形生成和气候采样使用的参数。
/// </summary>
public sealed class WorldTerrainRules
{
    /// <summary>
    /// 地形生成器的类型。
    /// </summary>
    public TerrainGenerationMode TerrainGenerationMode { get; set; } = TerrainGenerationMode.Continent;

    /// <summary>
    /// 岛屿在 X、Z 轴上的尺寸。
    /// </summary>
    public Vector2 IslandSize { get; set; } = new(400f, 400f);

    /// <summary>
    /// 生物群系尺寸倍率。
    /// </summary>
    public float BiomeSize { get; set; } = 1f;

    /// <summary>
    /// 地形基准高度。
    /// </summary>
    public int TerrainLevel { get; set; } = 64;

    /// <summary>
    /// 海岸线粗糙度。
    /// </summary>
    public float ShoreRoughness { get; set; } = 0.5f;

    /// <summary>
    /// 地形表面方块编号，由 Game 层根据当前方块表填充。
    /// </summary>
    public int TerrainBlockIndex { get; set; }

    /// <summary>
    /// 海洋方块编号，由 Game 层根据当前方块表填充。
    /// </summary>
    public int TerrainOceanBlockIndex { get; set; }

    /// <summary>
    /// 温度偏移量。
    /// </summary>
    public float TemperatureOffset { get; set; }

    /// <summary>
    /// 湿度偏移量。
    /// </summary>
    public float HumidityOffset { get; set; }

    /// <summary>
    /// 海平面偏移量。
    /// </summary>
    public int SeaLevelOffset { get; set; }
}
