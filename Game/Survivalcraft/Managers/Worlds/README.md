# 世界与模板管理

负责存档列表、导入与导出、版本管理、植物数据及实体资源库。

## 文件说明

- [`DatabaseManager.cs`](DatabaseManager.cs) · 建立实体、组件和子系统模板数据库。
- [`EntityResourceManager.cs`](EntityResourceManager.cs) · 管理`Entity` 资源。主要入口包括 `BeginLoad`、`LoadFile`、`LoadEntries`。
- [`PlantsManager.cs`](PlantsManager.cs) · 管理植物。主要入口包括 `GetTreeTrunkValue`、`GetTreeLeavesValue`、`GetTreeBrushes`。
- [`VersionsManager.cs`](VersionsManager.cs) · 管理`Versions`。包含 `VersionsManager`、`Platform`。
- [`WorldsManager.cs`](WorldsManager.cs) · 枚举存档并负责世界的创建、修改、导入与导出。

## 相关入口

- [存档管理](WorldsManager.cs)
- [模板数据库](DatabaseManager.cs)
