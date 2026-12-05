# 下载规则与状态

定义下载队列项、状态迁移、下载源选择和传输相关规则。

## 文件说明

- [`CommunityDownloadQueueItem.cs`](CommunityDownloadQueueItem.cs) · 定义社区下载队列物品。
- [`CommunityDownloadQueueStateMachine.cs`](CommunityDownloadQueueStateMachine.cs) · 下载队列的纯状态转换规则。
- [`CommunityDownloadSourceModels.cs`](CommunityDownloadSourceModels.cs) · 定义社区下载来源数据模型。
- [`CommunityDownloadSourceResolver.cs`](CommunityDownloadSourceResolver.cs) · 查找或解析社区下载来源。主要入口包括 `ResolveUrl`。
- [`CommunityTransferProgress.cs`](CommunityTransferProgress.cs) · 定义社区传输进度。
- [`CommunityUploadFileNaming.cs`](CommunityUploadFileNaming.cs) · 实现社区上传文件 `Naming`，提供 `MakeWorldFileName`、`MakeSafeFileName`、`SanitizeFileName` 等入口。
- [`CommunityUploadModels.cs`](CommunityUploadModels.cs) · 定义社区上传 `Models`可用的枚举选项，包括 `Preparing`、`Exporting`、`RequestingCredentials`、`Uploading`、`Registering`、`Completed`。
