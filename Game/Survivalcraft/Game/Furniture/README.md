# 家具设计与几何

包含家具设计、模型几何、套组、交互模式和家具物品栏面板数据。

## 文件说明

- [`FurnitureDesign.cs`](FurnitureDesign.cs) · 实现家具设计，提供 `SetValues`、`GetDefaultName`、`GetCollisionBoxes` 等入口。
- [`FurnitureGeometry.cs`](FurnitureGeometry.cs) · 定义家具几何。
- [`FurnitureInteractionMode.cs`](FurnitureInteractionMode.cs) · 定义家具 `Interaction`可用的模式，包括 `None`、`Multistate`、`ElectricButton`、`ElectricSwitch`、`ConnectedMultistate`。
- [`FurnitureInventoryPanel.cs`](FurnitureInventoryPanel.cs) · 实现家具物品栏面板，提供 `UpdateCeases`、`Invalidate`、`Populate` 等入口。
- [`FurnitureSet.cs`](FurnitureSet.cs) · 定义家具 `Set`。
