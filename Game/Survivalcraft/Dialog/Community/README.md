# 社区对话框

显示社区登录、帖子详情、版本选择、下载进度、依赖缺失和导入冲突等交互界面。

## 文件说明

- [`CommunityDownloadDialog.cs`](CommunityDownloadDialog.cs) · 显示社区下载对话框并处理提交、关闭等界面事件。主要入口包括 `SetProgress`、`SetCompleted`、`SetFailed`。
- [`CommunityDownloadFailureDialog.cs`](CommunityDownloadFailureDialog.cs) · 显示社区下载 `Failure`对话框并处理提交、关闭等界面事件。
- [`CommunityDownloadQueueDialog.cs`](CommunityDownloadQueueDialog.cs) · 显示社区下载队列对话框并处理提交、关闭等界面事件。
- [`CommunityFiltersDialog.cs`](CommunityFiltersDialog.cs) · 显示社区 `Filters`对话框并处理提交、关闭等界面事件。
- [`CommunityImportOverwriteDialog.cs`](CommunityImportOverwriteDialog.cs) · 显示社区导入覆盖对话框并处理提交、关闭等界面事件。
- [`CommunityLoginDialog.cs`](CommunityLoginDialog.cs) · 显示社区登录对话框并处理提交、关闭等界面事件。主要入口包括 `SetBusy`、`SetError`。
- [`CommunityMissingDependenciesDialog.cs`](CommunityMissingDependenciesDialog.cs) · 显示社区缺失 `Dependencies`对话框并处理提交、关闭等界面事件。主要入口包括 `GetCollapsedGroupMessageToken`、`CompareFilesByPreferredVersion`、`CompareTo`。
- [`CommunityModReviewDialog.cs`](CommunityModReviewDialog.cs) · 显示社区模组评价对话框并处理提交、关闭等界面事件。
- [`CommunityModVersionsDialog.cs`](CommunityModVersionsDialog.cs) · 显示社区模组 `Versions`对话框并处理提交、关闭等界面事件。
- [`CommunityModpackFileConflictDialog.cs`](CommunityModpackFileConflictDialog.cs) · 显示社区整合包文件冲突对话框并处理提交、关闭等界面事件。
- [`CommunityPostDetailsDialog.cs`](CommunityPostDetailsDialog.cs) · 显示社区帖子 `Details`对话框并处理提交、关闭等界面事件。主要入口包括 `UpdateCeases`、`BuildPostWebUrl`。
- [`EditCommunityServerInfoDialog.cs`](EditCommunityServerInfoDialog.cs) · 显示编辑社区服务器对话框并处理提交、关闭等界面事件。
- [`EditDownloadSourceInfoDialog.cs`](EditDownloadSourceInfoDialog.cs) · 显示`Edit` 下载来源信息对话框并处理提交、关闭等界面事件。
- [`MoreCommunityLinkDialog.cs`](MoreCommunityLinkDialog.cs) · 显示`More` 社区 `Link`对话框并处理提交、关闭等界面事件。
- [`PublishCommunityLinkDialog.cs`](PublishCommunityLinkDialog.cs) · 显示发布社区 `Link`对话框并处理提交、关闭等界面事件。主要入口包括 `GetFilenameFromLink`。
- [`RateCommunityContentDialog.cs`](RateCommunityContentDialog.cs) · 显示`Rate` 社区内容对话框并处理提交、关闭等界面事件。
- [`ReportCommunityContentDialog.cs`](ReportCommunityContentDialog.cs) · 显示举报社区内容对话框并处理提交、关闭等界面事件。
- [`RestartConfirmDialog.cs`](RestartConfirmDialog.cs) · 显示重启确认对话框并处理提交、关闭等界面事件。主要入口包括 `ShowModImportRestartConfirm`。
- [`SelectCommunityServerDialog.cs`](SelectCommunityServerDialog.cs) · 显示选择社区服务器对话框并处理提交、关闭等界面事件。主要入口包括 `UpdateServerList`、`AddServer`、`RemoveServer`。
- [`SelectDownloadSourceDialog.cs`](SelectDownloadSourceDialog.cs) · 显示选择下载来源对话框并处理提交、关闭等界面事件。主要入口包括 `UpdateList`、`SetDefault`、`AddSource`。
