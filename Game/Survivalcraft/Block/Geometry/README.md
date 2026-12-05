# 方块几何

提供立方体、交叉面、平面等共享几何实现，以及染色状态的编码。

## 文件说明

- [`AlphaTestCubeBlock.cs`](AlphaTestCubeBlock.cs) · 定义`AlphaTest` 立方体的方块或物品形态，沿用 `CubeBlock` 的基础实现。
- [`CrossBlock.cs`](CrossBlock.cs) · 定义交叉面的方块或物品形态。
- [`CubeBlock.cs`](CubeBlock.cs) · 定义立方体的方块或物品形态。主要入口包括 `GetExpectedDropExperience`、`CreateDebrisParticleSystem`、`GetCategory`。
- [`CubePaint.cs`](CubePaint.cs) · 实现立方体染色，提供 `GetPaintColor`、`Paint`、`AddDrops` 等入口。
- [`FlatBlock.cs`](FlatBlock.cs) · 定义平面的方块或物品形态。主要入口包括 `GetDrawDemand`。
- [`PaintStateCodec.cs`](PaintStateCodec.cs) · 实现染色 `StateCodec`，提供 `ReadColor`、`WriteColor` 等入口。
- [`PaintedCubeBlock.cs`](PaintedCubeBlock.cs) · 定义染色立方体的方块或物品形态，沿用 `CubeBlock` 的基础实现。主要入口包括 `PaintedCubeBlock`、`GetPaintColor`、`Paint`。
