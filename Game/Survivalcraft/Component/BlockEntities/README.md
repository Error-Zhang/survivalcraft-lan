# 方块实体组件

保存箱子、工作台、熔炉和发射器等方块的实体状态及功能。

## 文件说明

- [`ComponentBlockEntity.cs`](ComponentBlockEntity.cs) · 将含状态的方块实体关联到世界中的地形单元。
- [`ComponentChest.cs`](ComponentChest.cs) · 提供箱子组件，挂载模板为 `Chest`。
- [`ComponentCraftingTable.cs`](ComponentCraftingTable.cs) · 提供工作台组件，挂载模板为 `CraftingTable`。主要入口包括 `GetSlotCapacity`、`AddSlotItems`、`RemoveSlotItems`。
- [`ComponentDispenser.cs`](ComponentDispenser.cs) · 提供发射器组件，挂载模板为 `Dispenser`。主要入口包括 `Dispense`、`DispenseItem`。
- [`ComponentFurnace.cs`](ComponentFurnace.cs) · 提供熔炉组件，挂载模板为 `Furnace`。主要入口包括 `GetSlotCapacity`、`AddSlotItems`、`RemoveSlotItems`。
