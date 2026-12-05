# 方块能力接口

描述可染色、可被活塞移动、可提供模型、配方或电路元件等选择性能力。

## 文件说明

- [`IBlockModelProvider.cs`](IBlockModelProvider.cs) · 约定支持方块模型提供器能力的方块接口。
- [`IClothingBlock.cs`](IClothingBlock.cs) · 定义`I` 衣物的方块或物品形态。
- [`ICraftingRecipeProvider.cs`](ICraftingRecipeProvider.cs) · 约定支持合成配方提供器能力的方块接口。
- [`IElectricElementBlock.cs`](IElectricElementBlock.cs) · 定义`IElectric` 元件的方块或物品形态。
- [`IElectricWireElementBlock.cs`](IElectricWireElementBlock.cs) · 定义`IElectric` 导线元件的方块或物品形态，沿用 `IElectricElementBlock` 的基础实现。
- [`IFurnitureAppearance.cs`](IFurnitureAppearance.cs) · 约定支持家具 `Appearance`能力的方块接口。
- [`IPaintableBlock.cs`](IPaintableBlock.cs) · 定义`IPaintable`的方块或物品形态。
- [`IPistonMovable.cs`](IPistonMovable.cs) · 约定支持活塞 `Movable`能力的方块接口。
- [`IPlantSupport.cs`](IPlantSupport.cs) · 约定支持植物 `Support`能力的方块接口。
