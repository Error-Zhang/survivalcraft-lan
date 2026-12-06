namespace Game;

// 跨高度的地形规则先生成整列，流送器随后按高度保留活跃分段。
public interface IColumnTerrainContentsGenerator : ITerrainContentsGenerator {
    void GenerateChunkContentsPass1(TerrainColumn column);

    void GenerateChunkContentsPass2(TerrainColumn column);

    void GenerateChunkContentsPass3(TerrainColumn column);

    void GenerateChunkContentsPass4(TerrainColumn column);
}
