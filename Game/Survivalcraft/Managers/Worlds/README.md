# 世界与模板管理

负责当前世界的运行、存档列表、导入与导出、版本管理、植物数据及实体资源库。

## 文件说明

- [`DatabaseManager.cs`](DatabaseManager.cs) · 建立实体、组件和子系统模板数据库。
- [`EntityResourceManager.cs`](EntityResourceManager.cs) · 管理`Entity` 资源。主要入口包括 `BeginLoad`、`LoadFile`、`LoadEntries`。
- [`GameManager.cs`](GameManager.cs) · 更新和关闭当前世界。
- [`GameManager.Loading.cs`](GameManager.Loading.cs) · 从磁盘或联机消息创建世界，注入应用服务与模组事件。
- [`GameManager.Saving.cs`](GameManager.Saving.cs) · 采集世界快照，按顺序写入项目文件。
- [`PlantsManager.cs`](PlantsManager.cs) · 管理植物。主要入口包括 `GetTreeTrunkValue`、`GetTreeLeavesValue`、`GetTreeBrushes`。
- [`VersionsManager.cs`](VersionsManager.cs) · 管理`Versions`。包含 `VersionsManager`、`Platform`。
- [`WorldsManager.cs`](WorldsManager.cs) · 枚举存档并负责世界的创建、修改、导入与导出。
- [`WorldsManager.Archives.cs`](WorldsManager.Archives.cs) · 导入和导出压缩包、写入快照、校验并恢复世界。

## 相关入口

- [存档管理](WorldsManager.cs)
- [模板数据库](DatabaseManager.cs)
