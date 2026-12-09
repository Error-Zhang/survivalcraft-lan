# 物品与物品栏数据

定义衣物、食物、合成配方、物品栏接口、扫描记录和掉落物。

## 文件说明

- [`ClothingData.cs`](ClothingData.cs) · 保存衣物数据。主要入口包括 `FromBlockValue`、`ApplyArmorProtection`、`UpdateGraduallyDamagedOverTime`。
- [`ClothingSlot.cs`](ClothingSlot.cs) · 实现衣物 `Slot`，提供 `AddClothingSlot` 等入口。
- [`CraftingRecipe.cs`](CraftingRecipe.cs) · 实现合成配方，提供 `Copy` 等入口。
- 食物标签由方块 `Food.Tags` 配置，动物偏好使用相同的标签名称。
- [`IInventory.cs`](IInventory.cs) · 约定物品栏相关实现可供调用的接口。
- [`Pickable.cs`](Pickable.cs) · 实现`Pickable`，提供 `InitializeData`、`UpdateTimeToRemove`、`UpdateMovement` 等入口。
- [`ScannedItemData.cs`](ScannedItemData.cs) · 保存`Scanned` 物品数据。
