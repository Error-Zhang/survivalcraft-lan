# 本地资源规则

描述本地模组集合、版本兼容性及依赖是否可用的判断规则。

## 文件说明

- [`LocalModCollectionRules.cs`](LocalModCollectionRules.cs) · 定义本地模组集合规则。主要入口包括 `OrderPendingMods`、`MarkDuplicatePackageNames`。
- [`ModCompatibility.cs`](ModCompatibility.cs) · 实现模组兼容性，提供 `Evaluate`、`IsCompatibleWithCurrentVersion`、`GetGameVersionIds` 等入口。
- [`ModDependencyAvailabilityRules.cs`](ModDependencyAvailabilityRules.cs) · 定义模组依赖可用性规则。主要入口包括 `Evaluate`、`MakePackageVersionKey`。
- [`ModDependencyInfo.cs`](ModDependencyInfo.cs) · 保存模组依赖信息。
- [`ModUpdateSelector.cs`](ModUpdateSelector.cs) · 实现模组更新 `Selector`，提供 `FindLatestVersion`、`FindBestFile`、`CompareVersions` 等入口。
- [`ModpackActivationRules.cs`](ModpackActivationRules.cs) · 定义整合包 `Activation`规则。主要入口包括 `BuildEnableChanges`、`BuildDisableChanges`。
- [`ModpackModMatcher.cs`](ModpackModMatcher.cs) · 实现整合包模组 `Matcher`，提供 `HasManagedMods`、`GetManagedModItems`、`BuildManagedSet` 等入口。
- [`ModpackPresenceRules.cs`](ModpackPresenceRules.cs) · 定义整合包 `Presence`规则。主要入口包括 `GetEmbeddedItems`、`IsItemDownloaded`、`IsItemInstalled`。
- [`ModpackPresenceSnapshot.cs`](ModpackPresenceSnapshot.cs) · 整合包在场判定用的本机资源快照（纯数据，自 PresenceManager 拆分独立文件）。
- [`ModpackRules.cs`](ModpackRules.cs) · 定义整合包规则。主要入口包括 `NormalizeManifest`、`TryGetEmbeddedFile`、`IsHttpUrl`。
