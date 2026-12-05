# 基础地形方块

定义空气、泥土、基岩、液体和火等在地形模拟中有专用逻辑的方块。

## 文件说明

- [`AirBlock.cs`](AirBlock.cs) · 定义空气的方块或物品形态，对应内置资源 ID `air`。
- [`BedrockBlock.cs`](BedrockBlock.cs) · 定义基岩的方块或物品形态，对应内置资源 ID `bedrock`。主要入口包括 `IsMovableByPiston`。
- [`DirtBlock.cs`](DirtBlock.cs) · 定义泥土的方块或物品形态，对应内置资源 ID `dirt`。主要入口包括 `IsSuitableForPlants`。
- [`FireBlock.cs`](FireBlock.cs) · 定义火焰的方块或物品形态，对应内置资源 ID `fire`。主要入口包括 `ShouldAvoid`、`HasFireOnFace`。
- [`FluidBlock.cs`](FluidBlock.cs) · 定义流体的方块或物品形态，沿用 `CubeBlock` 的基础实现。主要入口包括 `IsTheSameFluid`、`GetLevelHeight`、`GenerateFluidTerrainVertices`。
- [`GrassBlock.cs`](GrassBlock.cs) · 定义草的方块或物品形态，对应内置资源 ID `grass`。主要入口包括 `CreateDebrisParticleSystem`、`IsSuitableForPlants`。
- [`MagmaBlock.cs`](MagmaBlock.cs) · 定义岩浆的方块或物品形态，对应内置资源 ID `magma`。主要入口包括 `ShouldAvoid`。
- [`SandBlock.cs`](SandBlock.cs) · 定义沙的方块或物品形态，对应内置资源 ID `sand`。主要入口包括 `IsSuitableForPlants`。
- [`ShadowBlock.cs`](ShadowBlock.cs) · 定义影子的方块或物品形态，对应内置资源 ID `shadow`。主要入口包括 `GetShadowStrength`、`SetShadowStrength`。
- [`SnowBlock.cs`](SnowBlock.cs) · 定义雪的方块或物品形态，对应内置资源 ID `snow`。
- [`SoilBlock.cs`](SoilBlock.cs) · 定义土壤的方块或物品形态，对应内置资源 ID `soil`。主要入口包括 `IsFaceNonAttachable`、`GetHydration`、`GetNitrogen`。
- [`WaterBlock.cs`](WaterBlock.cs) · 定义水的方块或物品形态，对应内置资源 ID `water`。主要入口包括 `GetFurnitureColor`。
