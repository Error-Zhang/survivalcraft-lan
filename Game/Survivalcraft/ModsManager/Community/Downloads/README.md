# 社区下载流程

处理下载源选择、更新和整合包下载，并向界面报告下载进度。

## 文件说明

- [`CommunityDownloadSourceManager.cs`](CommunityDownloadSourceManager.cs) · 管理社区下载来源。主要入口包括 `FromString`、`Clone`、`SetPendingDefaultName`。
- [`DownloadFlowManager.ModpackDownload.cs`](DownloadFlowManager.ModpackDownload.cs) · 包含 `DownloadFlowManager` 的整合包下载功能实现。主要入口包括 `StartModpackDownload`、`BuildModpackConfirmBody`、`IsBundledItem`。
- [`DownloadFlowManager.QueueDialog.cs`](DownloadFlowManager.QueueDialog.cs) · 显示下载 `FlowManager.Queue`对话框并处理提交、关闭等界面事件。主要入口包括 `LoadQueue`、`SaveQueue`、`TryShowRestoredDownloadPromptOnEnter`。
- [`DownloadFlowManager.Update.cs`](DownloadFlowManager.Update.cs) · 包含 `DownloadFlowManager` 的更新功能实现。
- [`DownloadFlowManager.cs`](DownloadFlowManager.cs) · 下载与整合包管线的进程级控制器，文件下载队列、进度对话框、整合包清单/子项下载。
