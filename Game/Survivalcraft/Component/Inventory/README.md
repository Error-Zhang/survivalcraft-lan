# 实体物品栏

包含物品栏基础实现、创造模式与家具物品栏、穿戴和掉落物拾取组件。

## 文件说明

- [`ComponentClothing.cs`](ComponentClothing.cs) · 提供衣物组件，挂载模板为 `Clothing`。主要入口包括 `OnSlotChange`、`SetSlotValue`、`AddNetSlotItems`。
- [`ComponentCreativeInventory.cs`](ComponentCreativeInventory.cs) · 提供创造物品栏组件，挂载模板为 `CreativeInventory`。主要入口包括 `SetSlotValue`、`OnSlotChange`、`GetSlotValue`。
- [`ComponentFurnitureInventory.cs`](ComponentFurnitureInventory.cs) · 提供家具物品栏组件，挂载模板为 `FurnitureInventory`。主要入口包括 `OnSlotChange`、`SetSlotValue`、`FillSlots`。
- [`ComponentInventory.cs`](ComponentInventory.cs) · 提供物品栏组件，挂载模板为 `Inventory`。主要入口包括 `GetSlotCapacity`。
- [`ComponentInventoryBase.cs`](ComponentInventoryBase.cs) · 实现库存槽位、物品数量和增减操作的基础逻辑。
- [`ComponentLoot.cs`](ComponentLoot.cs) · 提供战利品组件，挂载模板为 `Loot`。主要入口包括 `ParseLootList`、`ParseLoot`。
- [`ComponentPickableGatherer.cs`](ComponentPickableGatherer.cs) · 提供掉落物拾取组件，由实体加载和运行。主要入口包括 `IsPickableInAttractRange`、`IsPickableInGatherRange`、`CanGatherPickable`。
