# 工具物品

包含铁锤、指南针、湿度计、桶等工具的专用方块实现。

## 文件说明

- [`CompassBlock.cs`](CompassBlock.cs) · 定义指南针的方块或物品形态，对应内置资源 ID `compass`。主要入口包括 `GetDrawDemand`。
- [`EmptyBucketBlock.cs`](EmptyBucketBlock.cs) · 定义空桶的方块或物品形态，对应内置资源 ID `empty_bucket`。主要入口包括 `GetDrawDemand`。
- [`HammerBlock.cs`](HammerBlock.cs) · 定义铁锤的方块或物品形态。主要入口包括 `HammerBlock`。
- [`HygrometerBlock.cs`](HygrometerBlock.cs) · 定义湿度计的方块或物品形态，对应内置资源 ID `hygrometer`。主要入口包括 `CreateElectricElement`、`GetConnectorType`、`GetConnectionMask`。
- [`IronHammerBlock.cs`](IronHammerBlock.cs) · 定义铁铁锤的方块或物品形态，对应内置资源 ID `iron_hammer`。
- [`MagmaBucketBlock.cs`](MagmaBucketBlock.cs) · 定义岩浆桶的方块或物品形态，对应内置资源 ID `magma_bucket`。主要入口包括 `GetDrawDemand`。
- [`PaintBucketBlock.cs`](PaintBucketBlock.cs) · 定义染色桶的方块或物品形态，对应内置资源 ID `paint_bucket`。主要入口包括 `GetDrawDemand`、`GetProceduralCraftingRecipes`、`GetColor`。
- [`PaintStripperBucketBlock.cs`](PaintStripperBucketBlock.cs) · 定义染色 `Stripper` 桶的方块或物品形态，对应内置资源 ID `paint_stripper_bucket`。主要入口包括 `GetDrawDemand`。
- [`ThermometerBlock.cs`](ThermometerBlock.cs) · 定义温度计的方块或物品形态，对应内置资源 ID `thermometer`。主要入口包括 `CreateElectricElement`、`GetConnectorType`、`GetConnectionMask`。
- [`ToolBlock.cs`](ToolBlock.cs) · 定义`Tool`的方块或物品形态。主要入口包括 `ToolBlock`、`GetDrawDemand`。
- [`WaterBucketBlock.cs`](WaterBucketBlock.cs) · 定义水桶的方块或物品形态，对应内置资源 ID `water_bucket`。主要入口包括 `GetDrawDemand`。
- [`WhistleBlock.cs`](WhistleBlock.cs) · 定义哨子的方块或物品形态，对应内置资源 ID `whistle`。主要入口包括 `GetDrawDemand`。
