# 植物方块

实现作物、树叶、藤蔓和水生植物的外观、状态及支撑条件。

## 文件说明

- [`BasePumpkinBlock.cs`](BasePumpkinBlock.cs) · 定义基础南瓜的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetDrawDemand`、`GetShadowStrength`、`GetFood`。
- [`BirchLeavesBlock.cs`](BirchLeavesBlock.cs) · 定义桦树树叶的方块或物品形态，对应内置资源 ID `birch_leaves`。
- [`BottomSuckerBlock.cs`](BottomSuckerBlock.cs) · 定义附底生物的方块或物品形态，沿用 `WaterBlock` 的基础实现。主要入口包括 `GetPlacementValue`、`GetFace`、`SetFace`。
- [`CactusBlock.cs`](CactusBlock.cs) · 定义仙人掌的方块或物品形态，对应内置资源 ID `cactus`。主要入口包括 `GetDrawDemand`、`ShouldAvoid`、`IsMovableByPiston`。
- [`CottonBlock.cs`](CottonBlock.cs) · 定义棉花的方块或物品形态，对应内置资源 ID `cotton`。主要入口包括 `GetShadowStrength`、`CreateDebrisParticleSystem`、`GetSize`。
- [`CottonWadBlock.cs`](CottonWadBlock.cs) · 定义棉花 `Wad`的方块或物品形态，对应内置资源 ID `cotton_wad`。
- [`DeciduousLeavesBlock.cs`](DeciduousLeavesBlock.cs) · 定义落叶树叶的方块或物品形态，沿用 `LeavesBlock` 的基础实现。主要入口包括 `GetLeavesBlockColor`、`GetLeavesItemColor`、`ShouldGenerateFace`。
- [`EvergreenLeavesBlock.cs`](EvergreenLeavesBlock.cs) · 定义`Evergreen` 树叶的方块或物品形态，沿用 `LeavesBlock` 的基础实现。
- [`FallenLeavesBlock.cs`](FallenLeavesBlock.cs) · 定义落叶层的方块或物品形态，对应内置资源 ID `fallen_leaves`。主要入口包括 `CreateDebrisParticleSystem`、`GetColor`。
- [`FlowerBlock.cs`](FlowerBlock.cs) · 定义`Flower`的方块或物品形态，沿用 `CrossBlock` 的基础实现。主要入口包括 `GetShadowStrength`、`GetIsSmall`、`SetIsSmall`。
- [`IvyBlock.cs`](IvyBlock.cs) · 定义藤蔓的方块或物品形态，对应内置资源 ID `ivy`。主要入口包括 `GetPlacementValue`、`CreateDebrisParticleSystem`、`GetFace`。
- [`KelpBlock.cs`](KelpBlock.cs) · 定义`Kelp`的方块或物品形态，对应内置资源 ID `kelp`。
- [`LargeDryBushBlock.cs`](LargeDryBushBlock.cs) · 定义`LargeDryBush`的方块或物品形态，对应内置资源 ID `large_dry_bush`。
- [`LeavesBlock.cs`](LeavesBlock.cs) · 定义树叶的方块或物品形态，沿用 `AlphaTestCubeBlock` 的基础实现。主要入口包括 `GetLeavesBlockColor`、`GetLeavesItemColor`、`CreateDebrisParticleSystem`。
- [`MimosaLeavesBlock.cs`](MimosaLeavesBlock.cs) · 定义合欢树叶的方块或物品形态，对应内置资源 ID `mimosa_leaves`。
- [`OakLeavesBlock.cs`](OakLeavesBlock.cs) · 定义橡树树叶的方块或物品形态，对应内置资源 ID `oak_leaves`。
- [`PoplarLeavesBlock.cs`](PoplarLeavesBlock.cs) · 定义杨树树叶的方块或物品形态，对应内置资源 ID `poplar_leaves`。
- [`PumpkinBlock.cs`](PumpkinBlock.cs) · 定义南瓜的方块或物品形态，对应内置资源 ID `pumpkin`。主要入口包括 `IsMovableByPiston`。
- [`RottenPumpkinBlock.cs`](RottenPumpkinBlock.cs) · 定义腐烂南瓜的方块或物品形态，对应内置资源 ID `rotten_pumpkin`。主要入口包括 `IsMovableByPiston`。
- [`RyeBlock.cs`](RyeBlock.cs) · 定义`Rye`的方块或物品形态，对应内置资源 ID `rye`。主要入口包括 `GetShadowStrength`、`CreateDebrisParticleSystem`、`GetSize`。
- [`SaplingBlock.cs`](SaplingBlock.cs) · 定义树苗的方块或物品形态，对应内置资源 ID `sapling`。
- [`SeaUrchinBlock.cs`](SeaUrchinBlock.cs) · 定义海胆的方块或物品形态，对应内置资源 ID `sea_urchin`。主要入口包括 `GetDrawDemand`、`CreateDebrisParticleSystem`。
- [`SeagrassBlock.cs`](SeagrassBlock.cs) · 定义`Seagrass`的方块或物品形态，对应内置资源 ID `seagrass`。
- [`SeedsBlock.cs`](SeedsBlock.cs) · 定义`Seeds`的方块或物品形态，对应内置资源 ID `seeds`。主要入口包括 `GetPlacementValue`。
- [`SpruceLeavesBlock.cs`](SpruceLeavesBlock.cs) · 定义云杉树叶的方块或物品形态，对应内置资源 ID `spruce_leaves`。主要入口包括 `GetLeavesBlockColor`、`GetLeavesItemColor`。
- [`StarfishBlock.cs`](StarfishBlock.cs) · 定义海星的方块或物品形态，对应内置资源 ID `starfish`。主要入口包括 `GetDrawDemand`、`CreateDebrisParticleSystem`。
- [`TallGrassBlock.cs`](TallGrassBlock.cs) · 定义`Tall` 草的方块或物品形态，对应内置资源 ID `tall_grass`。主要入口包括 `GetShadowStrength`、`CreateDebrisParticleSystem`、`GetIsSmall`。
- [`TallSpruceLeavesBlock.cs`](TallSpruceLeavesBlock.cs) · 定义高云杉树叶的方块或物品形态，对应内置资源 ID `tall_spruce_leaves`。主要入口包括 `GetLeavesBlockColor`、`GetLeavesItemColor`。
- [`WaterPlantBlock.cs`](WaterPlantBlock.cs) · 定义水生植物的方块或物品形态，沿用 `WaterBlock` 的基础实现。主要入口包括 `GetPlacementValue`。
- [`WoodBlock.cs`](WoodBlock.cs) · 定义木质的方块或物品形态，沿用 `CubeBlock` 的基础实现。主要入口包括 `WoodBlock`、`GetPlacementValue`、`GetCutFace`。

## 相关入口

- [植物生长与交互](../../Subsystem/BlockBehavior/Plants/README.md)
