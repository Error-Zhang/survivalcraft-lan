# 建筑方块

包含门、梯子、台阶、斜梯、标牌等建筑方块的状态和形状。

## 文件说明

- [`AttachedSignBlock.cs`](AttachedSignBlock.cs) · 定义`Attached` 标牌的方块或物品形态，沿用 `SignBlock` 的基础实现。主要入口包括 `CreateDebrisParticleSystem`、`GetDrawDemand`、`GetPaintColor`。
- [`DiamondBlock.cs`](DiamondBlock.cs) · 定义钻石的方块或物品形态，对应内置资源 ID `diamond`。主要入口包括 `IsMovableByPiston`。
- [`DirtSlabBlock.cs`](DirtSlabBlock.cs) · 定义泥土半砖的方块或物品形态，对应内置资源 ID `dirt_slab`。主要入口包括 `Paint`、`GetPaintColor`。
- [`DirtStairsBlock.cs`](DirtStairsBlock.cs) · 定义泥土楼梯的方块或物品形态，对应内置资源 ID `dirt_stairs`。主要入口包括 `Paint`、`GetPaintColor`。
- [`DoorBlock.cs`](DoorBlock.cs) · 定义门的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetDrawDemand`、`GetShadowStrength`、`GetPlacementValue`。
- [`DoorState.cs`](DoorState.cs) · 记录门状态。
- [`FenceBlock.cs`](FenceBlock.cs) · 定义栅栏的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetCategory`、`CreateDebrisParticleSystem`、`IsFaceNonAttachable`。
- [`FenceGateBlock.cs`](FenceGateBlock.cs) · 定义栅栏门的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetCategory`、`GetPlacementValue`、`CreateDebrisParticleSystem`。
- [`FramedGlassBlock.cs`](FramedGlassBlock.cs) · 定义`Framed` 玻璃的方块或物品形态，对应内置资源 ID `framed_glass`。主要入口包括 `ShouldGenerateFace`、`IsNonAttachable`、`IsCollapseSupportBlock`。
- [`GlassBlock.cs`](GlassBlock.cs) · 定义玻璃的方块或物品形态，对应内置资源 ID `glass`。主要入口包括 `GetFurnitureSubsetType`、`ShouldGenerateFace`、`IsNonAttachable`。
- [`LadderBlock.cs`](LadderBlock.cs) · 定义梯子的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetDrawDemand`、`GetPlacementValue`、`GetFace`。
- [`PostedSignBlock.cs`](PostedSignBlock.cs) · 定义`Posted` 标牌的方块或物品形态，沿用 `SignBlock` 的基础实现。主要入口包括 `GetCategory`、`CreateDebrisParticleSystem`、`GetDrawDemand`。
- [`SignBlock.cs`](SignBlock.cs) · 定义标牌的方块或物品形态。主要入口包括 `GetSignSurfaceBlockMesh`、`GetSignSurfaceNormal`。
- [`SlabBlock.cs`](SlabBlock.cs) · 定义半砖的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetPlacementValue`、`CreateDebrisParticleSystem`、`GetDrawDemand`。
- [`StairsBlock.cs`](StairsBlock.cs) · 定义楼梯的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `StairsBlock`、`GetPlacementValue`、`GetDrawDemand`。
- [`TrapdoorBlock.cs`](TrapdoorBlock.cs) · 定义活板门的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetDrawDemand`、`GetPlacementValue`、`CreateElectricElement`。
- [`WindowBlock.cs`](WindowBlock.cs) · 定义`Window`的方块或物品形态，对应内置资源 ID `window`。主要入口包括 `IsNonAttachable`、`IsCollapseSupportBlock`。
