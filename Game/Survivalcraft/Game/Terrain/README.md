# 地形

地形列管理同一 XZ 的环境信息和三维区块。方块数据以 16×16×16 分段保存在体素引擎中。

| 目录 | 负责的工作 |
| --- | --- |
| [Terrain.cs](Terrain.cs) | 地形列索引、坐标转换与格子访问。 |
| [Data](Data/) | 列数据、驻留标记和更新状态。 |
| [Storage](Storage/) | 按 XYZ 读写分段和列元数据，接入游戏文件系统。 |
| [Generation](Generation/) | 地形生成规则、笔刷和生成步骤。 |
| [Streaming](Streaming/) | 根据玩家位置和视距更新驻留区，安排加载、保存和联机收发。 |
| [Lighting](Lighting/) | 地形天光、人工光源和相邻区块传播。 |
| [Queries](Queries/) | 方块面、液体信息和射线查询结果。 |
| [Rendering](Rendering/) | 网格、地形顶点、绘制批次和缓冲区。 |

新增可独立生成分段的规则时，实现 [ISectionTerrainContentsGenerator](Generation/ISectionTerrainContentsGenerator.cs)。同一世界和坐标的分段内容应当独立于请求顺序。需要跨高度上下文的规则使用 [IColumnTerrainContentsGenerator](Generation/IColumnTerrainContentsGenerator.cs)，由流送器在生成后按高度卸载分段。模组通过 `CreateTerrainContentsGenerator` 在世界初始化时注册自己的实现。通用体素算法和存储格式见 [Engine.Voxels](../../../../Engine/Voxels/)。

读入完整的标准地形存档时，仅展开当前请求的高度分段。其余分段保留已校验的压缩记录，供天光和顶高查询以及后续驻留使用。关闭洞穴与附加地物的未生成标准列，可以省略已证实位于完整岩层之下的未请求区段。具有跨高度依赖的地表和地物在所需上下文中生成。
