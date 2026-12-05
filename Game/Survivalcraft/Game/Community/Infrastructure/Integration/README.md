# 社区流程集成

连接社区上传、整合包导入和模组依赖解析等游戏侧功能。

## 文件说明

- [`CommunityUploadFileProvider.cs`](CommunityUploadFileProvider.cs) · 提供社区上传文件。主要入口包括 `PrepareWorld`、`PrepareLocalResource`、`OpenRead`。
- [`ICommunityUploadFileProvider.cs`](ICommunityUploadFileProvider.cs) · 提供`I` 社区上传文件。
- [`IModpackItemImporter.cs`](IModpackItemImporter.cs) · 约定整合包物品 `Importer`相关实现可供调用的接口。
- [`ModDependencyParser.cs`](ModDependencyParser.cs) · 解析模组依赖。主要入口包括 `GetDependencies`。
- [`ModpackItemImporter.cs`](ModpackItemImporter.cs) · 导入单个整合包项目，集中保留模组元数据校验和游戏内容写入。
- [`PendingLocalModActions.cs`](PendingLocalModActions.cs) · 实现`Pending` 本地模组 `Actions`，提供 `SetManualDisabledState` 等入口。
- [`PendingLocalModCompatibilityOverrideCache.cs`](PendingLocalModCompatibilityOverrideCache.cs) · 缓存`Pending` 本地模组兼容性 `Override`。主要入口包括 `Remember`、`Matches`。
