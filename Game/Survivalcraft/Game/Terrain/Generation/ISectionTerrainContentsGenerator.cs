namespace Game;

// 实现此接口的生成器可直接生成请求的分段。任意高度和请求顺序下，同一坐标生成的内容必须一致。
public interface ISectionTerrainContentsGenerator : ITerrainContentsGenerator {
    void GenerateColumnMetadata(TerrainColumn column);

    void GenerateSections(TerrainColumn column, uint sectionMask);
}
