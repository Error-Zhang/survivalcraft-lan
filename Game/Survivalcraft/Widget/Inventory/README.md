# 物品栏与合成控件

用于显示方块图标、槽位、箱子、创造物品栏、工作台与熔炉等游戏界面。

## 文件说明

- [`BlockIconWidget.cs`](BlockIconWidget.cs) · 实现方块图标控件的显示或交互逻辑。主要入口包括 `MeasureOverride`。
- [`ChestWidget.cs`](ChestWidget.cs) · 实现箱子控件的显示或交互逻辑。
- [`ClothingWidget.cs`](ClothingWidget.cs) · 实现衣物控件的显示或交互逻辑。
- [`CraftingRecipeSlotWidget.cs`](CraftingRecipeSlotWidget.cs) · 实现合成配方槽位控件的显示或交互逻辑。主要入口包括 `SetIngredient`、`SetResult`、`MeasureOverride`。
- [`CraftingRecipeWidget.cs`](CraftingRecipeWidget.cs) · 实现合成配方控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`UpdateWidgets`。
- [`CraftingTableWidget.cs`](CraftingTableWidget.cs) · 实现工作台控件的显示或交互逻辑。
- [`CreativeInventoryWidget.cs`](CreativeInventoryWidget.cs) · 实现创造物品栏控件的显示或交互逻辑。主要入口包括 `GetCategoryName`。
- [`DispenserWidget.cs`](DispenserWidget.cs) · 实现发射器控件的显示或交互逻辑。
- [`FullInventoryWidget.cs`](FullInventoryWidget.cs) · 实现完整物品栏控件的显示或交互逻辑。
- [`FurnaceWidget.cs`](FurnaceWidget.cs) · 实现熔炉控件的显示或交互逻辑。
- [`InventorySlotWidget.cs`](InventorySlotWidget.cs) · 实现物品栏槽位控件的显示或交互逻辑。主要入口包括 `AssignInventorySlot`、`MeasureOverride`、`DragOver`。
- [`ShortInventoryWidget.cs`](ShortInventoryWidget.cs) · 实现快捷物品栏控件的显示或交互逻辑。主要入口包括 `AssignComponents`、`MeasureOverride`。
- [`SmeltingRecipeWidget.cs`](SmeltingRecipeWidget.cs) · 实现熔炼配方控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`UpdateWidgets`。
