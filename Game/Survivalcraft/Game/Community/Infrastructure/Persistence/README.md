# 社区本地存储

读写登录状态、下载队列、游玩时长、设置及其他本地社区数据。

## 文件说明

- [`CommunityCredentialStore.cs`](CommunityCredentialStore.cs) · 负责凭据文件的加密、解密和旧格式迁移。
- [`CommunityDownloadQueuePersistence.cs`](CommunityDownloadQueuePersistence.cs) · 实现社区下载队列持久化，提供 `Restore`、`CreateTempFilePath` 等入口。
- [`CommunityDownloadQueueStore.cs`](CommunityDownloadQueueStore.cs) · 保存及恢复社区下载队列。
- [`CommunityPlayedTimeStore.cs`](CommunityPlayedTimeStore.cs) · 保存及恢复社区 `Played` 时间。主要入口包括 `CreateEmpty`。
- [`CommunityStoragePaths.cs`](CommunityStoragePaths.cs) · 集中维护中文社区的本地存储路径，避免业务代码重复拼接用户目录。
- [`JsonFileStore.cs`](JsonFileStore.cs) · 统一处理本地 JSON 文件的读写。
- [`LocalModReviewStore.cs`](LocalModReviewStore.cs) · 保存及恢复本地模组评价。
- [`ModpackActivationState.cs`](ModpackActivationState.cs) · 记录整合包 `Activation`状态。主要入口包括 `LoadResolved`、`MatchesRecord`。
- [`ModpackRegistry.cs`](ModpackRegistry.cs) · 维护整合包注册表。主要入口包括 `SaveManifest`、`SaveArchive`、`ReadResources`。
- [`ModpackStateStore.cs`](ModpackStateStore.cs) · 保存及恢复整合包 `State`。
