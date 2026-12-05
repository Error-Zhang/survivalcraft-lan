# 社区控件

显示模组版本、下载队列、缺失依赖、社区提示和树形列表。

## 文件说明

- [`CommunityDownloadQueueItemWidget.cs`](CommunityDownloadQueueItemWidget.cs) · 实现社区下载队列物品控件的显示或交互逻辑。主要入口包括 `ApplySelection`。
- [`CommunityMissingDependencyDisplayData.cs`](CommunityMissingDependencyDisplayData.cs) · 保存社区缺失依赖 `Display`数据。包含 `CommunityMissingDependencyFileDisplayData`、`CommunityMissingDependencyGroupDisplayData`、`CommunityMissingDependencyPackageDisplayData`。
- [`CommunityMissingDependencyFileWidget.cs`](CommunityMissingDependencyFileWidget.cs) · 实现社区缺失依赖文件控件的显示或交互逻辑。主要入口包括 `Bind`。
- [`CommunityMissingDependencyGroupWidget.cs`](CommunityMissingDependencyGroupWidget.cs) · 实现社区缺失依赖 `Group`控件的显示或交互逻辑。主要入口包括 `Bind`、`SetExpanded`、`TryGetClickedFile`。
- [`CommunityMissingDependencyPackageHeaderWidget.cs`](CommunityMissingDependencyPackageHeaderWidget.cs) · 实现社区缺失依赖 `PackageHeader`控件的显示或交互逻辑。主要入口包括 `Bind`。
- [`CommunityMissingDependencyPackageWidget.cs`](CommunityMissingDependencyPackageWidget.cs) · 实现社区缺失依赖 `Package`控件的显示或交互逻辑。主要入口包括 `Bind`。
- [`CommunityModVersionData.cs`](CommunityModVersionData.cs) · 保存社区模组版本数据。包含 `CommunityModVersionDisplayData`、`CommunityModFileDisplayData`。
- [`CommunityModVersionFileWidget.cs`](CommunityModVersionFileWidget.cs) · 实现社区模组版本文件控件的显示或交互逻辑。主要入口包括 `Bind`。
- [`CommunityModVersionWidget.cs`](CommunityModVersionWidget.cs) · 实现社区模组版本控件的显示或交互逻辑。主要入口包括 `Bind`、`SetExpanded`、`TryGetClickedFile`。
- [`CommunityToastWidget.cs`](CommunityToastWidget.cs) · 实现社区 `Toast`控件的显示或交互逻辑。主要入口包括 `Show`、`Hide`。
- [`CommunityTreeViewWidget.cs`](CommunityTreeViewWidget.cs) · 引擎 TreeViewWidget 的 mod 侧替代，补上行组件重建的可见性。
