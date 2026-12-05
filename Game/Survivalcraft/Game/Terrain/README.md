# 地形数据与生成

包含区块数据、地形生成、序列化、网格更新、射线查询和渲染。

## 文件说明

- [`CellFace.cs`](CellFace.cs) · 用地形单元坐标和面索引表示方块的一个面。
- [`ChunkGenerationStep.cs`](ChunkGenerationStep.cs) · 定义一项区块生成步骤，包括执行顺序、名称和对地形区块执行的生成操作。
- [`FluidInfo.cs`](FluidInfo.cs) · 描述地形液体查询得到的流体类型和状态。
- [`GeometrySubsetType.cs`](GeometrySubsetType.cs) · 区分地形网格的不透明、透明裁剪和透明绘制子集。
- [`ITerrainContentsGenerator.cs`](ITerrainContentsGenerator.cs) · 约定地形生成器提供的生成阶段和环境查询。
- [`Terrain.cs`](Terrain.cs) · 组织地形区块及各单元的方块值，提供坐标换算和数据访问接口。
- [`TerrainBrush.cs`](TerrainBrush.cs) · 将可重复使用的方块集合绘入地形，供地形生成和结构放置使用。
- [`TerrainChunk.cs`](TerrainChunk.cs) · 保存单个地形区块的方块、环境和更新状态。
- [`TerrainChunkGeometry.cs`](TerrainChunkGeometry.cs) · 组织单个区块渲染使用的地形几何。
- [`TerrainChunkSliceGeometry.cs`](TerrainChunkSliceGeometry.cs) · 存放区块单个高度切片的地形几何。
- [`TerrainChunkState.cs`](TerrainChunkState.cs) · 定义地形区块从等待加载、生成到光照和几何更新的各阶段状态。
- [`TerrainContentsGenerator24.cs`](TerrainContentsGenerator24.cs) · 生成标准世界的地形及其中的植被、矿物和结构。
- [`TerrainContentsGeneratorFlat.cs`](TerrainContentsGeneratorFlat.cs) · 为平坦世界生成地形、地层和基础环境数据。
- [`TerrainGenerationMode.cs`](TerrainGenerationMode.cs) · 列出大陆、岛屿及两种平坦世界生成模式。
- [`TerrainGeometry.cs`](TerrainGeometry.cs) · 按可绘制子集组织地形网格和几何缓冲。
- [`TerrainGeometryDynamicArray.cs`](TerrainGeometryDynamicArray.cs) · 提供可动态增长的地形几何数据缓冲区。
- [`TerrainGeometrySubset.cs`](TerrainGeometrySubset.cs) · 按渲染用途存放一组地形网格的顶点与索引。
- [`TerrainRaycastResult.cs`](TerrainRaycastResult.cs) · 保存地形射线命中的单元格面、距离及方块值。
- [`TerrainRenderer.cs`](TerrainRenderer.cs) · 将可见区块的地形网格组织成渲染批次并执行绘制。
- [`TerrainSerializer23.cs`](TerrainSerializer23.cs) · 读写相应版本的地形区块存档数据。
- [`TerrainUpdater.cs`](TerrainUpdater.cs) · 围绕玩家等更新位置安排区块加载、生成、光照和网格更新。
- [`TerrainVertex.cs`](TerrainVertex.cs) · 定义地形顶点的位置、纹理坐标、颜色等数据。

## 相关入口

- [地形数据](Terrain.cs)
- [区块更新](TerrainUpdater.cs)
- [地形系统](../../../../docs/TerrainSystem.md)
