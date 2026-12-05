# 专用物品和方块

包含船、家具、地毯、围栏变体和容器等各自带有专用外观或数据的类型。

## 文件说明

- [`BasaltFenceBlock.cs`](BasaltFenceBlock.cs) · 定义玄武岩栅栏的方块或物品形态，对应内置资源 ID `basalt_fence`。主要入口包括 `ShouldConnectTo`。
- [`BoatBlock.cs`](BoatBlock.cs) · 定义船的方块或物品形态，对应内置资源 ID `boat`。主要入口包括 `GetDrawDemand`。
- [`BrickBlock.cs`](BrickBlock.cs) · 定义砖的方块或物品形态，对应内置资源 ID `brick`。主要入口包括 `GetDrawDemand`。
- [`BrickFenceBlock.cs`](BrickFenceBlock.cs) · 定义砖栅栏的方块或物品形态，对应内置资源 ID `brick_fence`。主要入口包括 `ShouldConnectTo`。
- [`BucketBlock.cs`](BucketBlock.cs) · 定义桶的方块或物品形态。
- [`CairnBlock.cs`](CairnBlock.cs) · 定义石堆的方块或物品形态，对应内置资源 ID `cairn`。主要入口包括 `GetDrawDemand`。
- [`CampfireBlock.cs`](CampfireBlock.cs) · 定义营火的方块或物品形态，对应内置资源 ID `campfire`。主要入口包括 `GetDrawDemand`、`GetPlacementValue`、`ShouldAvoid`。
- [`CarpetBlock.cs`](CarpetBlock.cs) · 定义地毯的方块或物品形态，对应内置资源 ID `carpet`。主要入口包括 `CreateDebrisParticleSystem`、`GetAdHocCraftingRecipe`、`GetColor`。
- [`ChestBlock.cs`](ChestBlock.cs) · 定义箱子的方块或物品形态，对应内置资源 ID `chest`。主要入口包括 `GetPlacementValue`。
- [`ChristmasTreeBlock.cs`](ChristmasTreeBlock.cs) · 定义`ChristmasTree`的方块或物品形态，对应内置资源 ID `christmas_tree`。主要入口包括 `GetDrawDemand`、`CreateDebrisParticleSystem`、`GetEmittedLightAmount`。
- [`ChunkBlock.cs`](ChunkBlock.cs) · 定义碎块的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetDrawDemand`。
- [`CraftingTableBlock.cs`](CraftingTableBlock.cs) · 定义工作台的方块或物品形态，对应内置资源 ID `crafting_table`。主要入口包括 `GetDrawDemand`。
- [`DispenserBlock.cs`](DispenserBlock.cs) · 定义发射器的方块或物品形态，对应内置资源 ID `dispenser`。主要入口包括 `GetPlacementValue`、`GetDirection`、`SetDirection`。
- [`ExperienceBlock.cs`](ExperienceBlock.cs) · 定义经验的方块或物品形态，对应内置资源 ID `experience`。主要入口包括 `GetTextureSlotCount`。
- [`FurBlock.cs`](FurBlock.cs) · 定义毛皮的方块或物品形态，对应内置资源 ID `fur`。主要入口包括 `GetDrawDemand`。
- [`FurnaceBlock.cs`](FurnaceBlock.cs) · 定义熔炉的方块或物品形态，对应内置资源 ID `furnace`。主要入口包括 `GetDrawDemand`、`GetPlacementValue`。
- [`FurnitureBlock.cs`](FurnitureBlock.cs) · 定义家具的方块或物品形态，对应内置资源 ID `furniture`。主要入口包括 `GetDrawDemand`、`GetShadowStrength`、`GetEmittedLightAmount`。
- [`GrassTrapBlock.cs`](GrassTrapBlock.cs) · 定义草陷阱的方块或物品形态，对应内置资源 ID `grass_trap`。主要入口包括 `GetDrawDemand`、`CreateDebrisParticleSystem`。
- [`GravestoneBlock.cs`](GravestoneBlock.cs) · 定义墓碑的方块或物品形态，对应内置资源 ID `gravestone`。主要入口包括 `GetDrawDemand`、`GetPlacementValue`、`GetRotation`。
- [`IngotBlock.cs`](IngotBlock.cs) · 定义锭的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetDrawDemand`。
- [`JackOLanternBlock.cs`](JackOLanternBlock.cs) · 定义`JackOLantern`的方块或物品形态，对应内置资源 ID `jack_o_lantern`。主要入口包括 `GetPlacementValue`、`GetDrawDemand`、`IsMovableByPiston`。
- [`LeatherBlock.cs`](LeatherBlock.cs) · 定义皮革的方块或物品形态，对应内置资源 ID `leather`。主要入口包括 `GetDrawDemand`。
- [`MagnetBlock.cs`](MagnetBlock.cs) · 定义磁铁的方块或物品形态，对应内置资源 ID `magnet`。主要入口包括 `GetDrawDemand`、`GetPlacementValue`。
- [`PigmentBlock.cs`](PigmentBlock.cs) · 定义`Pigment`的方块或物品形态，对应内置资源 ID `pigment`。
- [`RodBlock.cs`](RodBlock.cs) · 定义杆的方块或物品形态，对应内置资源 ID `rod`。主要入口包括 `GetDrawDemand`。
- [`SaddleBlock.cs`](SaddleBlock.cs) · 定义鞍的方块或物品形态，对应内置资源 ID `saddle`。主要入口包括 `GetDrawDemand`。
- [`SnowballBlock.cs`](SnowballBlock.cs) · 定义雪球的方块或物品形态，对应内置资源 ID `snowball`。主要入口包括 `GetDrawDemand`。
- [`SpikedPlankBlock.cs`](SpikedPlankBlock.cs) · 定义钉板的方块或物品形态，对应内置资源 ID `spiked_plank`。主要入口包括 `ShouldAvoid`、`GetSpikesState`、`SetSpikesState`。
- [`StickBlock.cs`](StickBlock.cs) · 定义木棍的方块或物品形态，对应内置资源 ID `stick`。主要入口包括 `GetDrawDemand`。
- [`StoneFenceBlock.cs`](StoneFenceBlock.cs) · 定义石栅栏的方块或物品形态，对应内置资源 ID `stone_fence`。主要入口包括 `ShouldConnectTo`。
- [`TorchBlock.cs`](TorchBlock.cs) · 定义火把的方块或物品形态，对应内置资源 ID `torch`。主要入口包括 `IsFurnitureEmissive`、`GetPlacementValue`、`GetDrawDemand`。
- [`TreasureGeneratorBlock.cs`](TreasureGeneratorBlock.cs) · 定义宝藏生成器的方块或物品形态，对应内置资源 ID `treasure_generator`。
- [`WickerLampBlock.cs`](WickerLampBlock.cs) · 定义`WickerLamp`的方块或物品形态，对应内置资源 ID `wicker_lamp`。主要入口包括 `IsFurnitureEmissive`。
