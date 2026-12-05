# 本地模组管理

查询已安装模组、可用版本、依赖和更新状态。

## 文件说明

- [`LocalModInstallStatus.cs`](LocalModInstallStatus.cs) · 社区帖子/版本相对本机模组的安装与更新状态判定，本地快照捕获、重复导入前的本地 已装文件探测、帖子 ID 关联（评价缓存多键 + 社区发布状态缓存）与版本比较。
- [`LocalModNetworkManager.Dependencies.cs`](LocalModNetworkManager.Dependencies.cs) · 包含 `LocalModNetworkManager` 的`Dependencies`功能实现。主要入口包括 `LookupModDependenciesAsync`。
- [`LocalModNetworkManager.UpdateCheck.cs`](LocalModNetworkManager.UpdateCheck.cs) · 包含 `LocalModNetworkManager` 的更新 `Check`功能实现。主要入口包括 `CheckCommunityUpdateAsync`。
- [`LocalModNetworkManager.Versions.cs`](LocalModNetworkManager.Versions.cs) · 包含 `LocalModNetworkManager` 的`Versions`功能实现。主要入口包括 `LoadModVersionsAsync`、`PrepareVersionsForDisplay`。
- [`LocalModNetworkManager.cs`](LocalModNetworkManager.cs) · 管理本地模组网络。主要入口包括 `StartUpdateCheck`、`TryTakeUpdateCheck`、`StartAutoUpdateScan`。
- [`LocalModPendingActionStore.cs`](LocalModPendingActionStore.cs) · “重启后再执行”的本地模组待处理动作存储，单独落盘，避免页面实例销毁后丢失动作。
- [`LocalModPostResolver.cs`](LocalModPostResolver.cs) · 查找或解析本地模组帖子。主要入口包括 `LoadPostDetailAsync`、`LoadVersionCatalogAsync`、`ResolvePostIdAsync`。
- [`LocalModReviewCache.cs`](LocalModReviewCache.cs) · 缓存本地模组评价。
- [`LocalModReviewState.cs`](LocalModReviewState.cs) · 本地资源评价缓存的进程级存储，按资源 key / 显示名 / 文件名多键映射评价与已发布帖子 ID， 让导入后、改名后、重开页面后都更容易复用历史关联。
- [`LocalModStateStore.cs`](LocalModStateStore.cs) · 保存及恢复本地模组 `State`。主要入口包括 `EnsureReviewsLoaded`、`SaveLocalModReviews`、`EnsurePendingActionsLoaded`。
- [`LocalModUpdateModels.cs`](LocalModUpdateModels.cs) · 可发起网络请求的 DTO 公共契约，按 RequestId 防陈旧（与请求 DTO 同层）。
- [`LocalResourceCollection.cs`](LocalResourceCollection.cs) · 实现本地资源集合，提供 `ScanFurniturePacks`、`ScanBlocksTextures`、`ScanCharacterSkins` 等入口。
- [`LocalResourceIdentity.cs`](LocalResourceIdentity.cs) · 实现本地资源 `Identity`，提供 `GetModStoragePath`、`MakeModReviewKey`、`MakeWorldReviewKey` 等入口。
- [`LocalReviewModels.cs`](LocalReviewModels.cs) · 定义本地评价数据模型。包含 `LocalPublishedCheckRequest`、`LocalPublishedCheckResult`、`LocalResourceScoreRequest`、`LocalResourceScoreResult`。
