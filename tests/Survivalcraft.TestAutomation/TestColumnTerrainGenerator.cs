using Engine;
using Game;

namespace Survivalcraft.TestAutomation;

internal sealed class TestColumnTerrainGenerator(SubsystemTerrain terrain) : IColumnTerrainContentsGenerator {
    readonly StandardTerrainGenerator m_inner = new(terrain);

    public int OceanLevel => m_inner.OceanLevel;

    public Vector3 FindCoarseSpawnPosition() => m_inner.FindCoarseSpawnPosition();

    public float CalculateOceanShoreDistance(float x, float z) => m_inner.CalculateOceanShoreDistance(x, z);

    public float CalculateHeight(float x, float z) => m_inner.CalculateHeight(x, z);

    public int CalculateTemperature(float x, float z) => m_inner.CalculateTemperature(x, z);

    public int CalculateHumidity(float x, float z) => m_inner.CalculateHumidity(x, z);

    public float CalculateMountainRangeFactor(float x, float z) => m_inner.CalculateMountainRangeFactor(x, z);

    public void GenerateChunkContentsPass1(TerrainColumn chunk) => m_inner.GenerateChunkContentsPass1(chunk);

    public void GenerateChunkContentsPass2(TerrainColumn chunk) => m_inner.GenerateChunkContentsPass2(chunk);

    public void GenerateChunkContentsPass3(TerrainColumn chunk) => m_inner.GenerateChunkContentsPass3(chunk);

    public void GenerateChunkContentsPass4(TerrainColumn chunk) => m_inner.GenerateChunkContentsPass4(chunk);
}
