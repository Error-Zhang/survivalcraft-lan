namespace Survivalcraft.Simulation;

/// <summary>
/// 创建世界地形规则的无资源默认值。
/// </summary>
public static class WorldTerrainDefaults {
    public static WorldTerrainRules Create(int terrainBlockIndex, int terrainOceanBlockIndex) => new() {
        TerrainBlockIndex = terrainBlockIndex,
        TerrainOceanBlockIndex = terrainOceanBlockIndex
    };
}
