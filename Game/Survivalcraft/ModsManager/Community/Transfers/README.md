# 下载队列与安装

协调下载队列、整合包下载、文件冲突和反馈上报。

## 文件说明

- [`DownloadQueueManager.cs`](DownloadQueueManager.cs) · 管理下载队列。主要入口包括 `SetCurrent`、`ClearCurrent`、`Enqueue`。
- [`IDownloadFeedbackReporter.cs`](IDownloadFeedbackReporter.cs) · 约定下载反馈 `Reporter`相关实现可供调用的接口。
- [`ModpackConflictManager.cs`](ModpackConflictManager.cs) · 管理整合包冲突。主要入口包括 `RequestAsync`、`TryMarkRequestDisplayed`、`Complete`。
- [`ModpackDownloader.cs`](ModpackDownloader.cs) · 实现整合包 `Downloader`，提供 `ExecuteAsync` 等入口。
- [`RemoteModpackInstaller.cs`](RemoteModpackInstaller.cs) · 实现`Remote` 整合包 `Installer`，提供 `ExecuteAsync` 等入口。
- [`TransferManager.cs`](TransferManager.cs) · 传输基础设施静态域，下载器/上传/队列持久化/下载反馈/来源解析的唯一接线， 对齐游戏本体 *Manager 静态域类风格（原组合根成员提升为静态成员）。
