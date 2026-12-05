# 社区 HTTP 接入

实现社区 API、登录、下载请求与下载反馈客户端。

## 文件说明

- [`CommunityApiClient.cs`](CommunityApiClient.cs) · 发送和处理社区 `Api`请求。主要入口包括 `GetJsonAsync`、`GetStringAsync`、`GetJsonResultAsync`。
- [`CommunityAuthClient.cs`](CommunityAuthClient.cs) · 发送和处理社区认证请求。主要入口包括 `LoginAsync`、`LogoutAsync`。
- [`CommunityDownloadFeedbackClient.cs`](CommunityDownloadFeedbackClient.cs) · 发送和处理社区下载反馈请求。主要入口包括 `ReportAsync`、`ResolveReportToken`、`BuildRequestUrl`。
- [`CommunityDownloadGuard.cs`](CommunityDownloadGuard.cs) · 下载防护，响应体大小上限。
- [`CommunityHttpDownloader.cs`](CommunityHttpDownloader.cs) · 负责 HTTP 下载、断点续传和临时文件读取，不包含 UI 文案或导入逻辑。
- [`CommunityModCatalogClient.cs`](CommunityModCatalogClient.cs) · 发送和处理社区模组目录请求。主要入口包括 `FindByPackageNameAsync`。
- [`CommunityPlayedTimeClient.cs`](CommunityPlayedTimeClient.cs) · 模组游玩时间上报客户端。
- [`CommunityTranslateClient.cs`](CommunityTranslateClient.cs) · 社区 /translate 接口封装。
- [`CommunityUnauthorizedNotifier.cs`](CommunityUnauthorizedNotifier.cs) · 平台 API 401/403 响应广播。
- [`CommunityUploadClient.cs`](CommunityUploadClient.cs) · 发送和处理社区上传请求。主要入口包括 `GetUpyunCredentialsAsync`、`UploadToUpyunAsync`、`RegisterUploadedFileAsync`。
- [`HttpClientProvider.cs`](HttpClientProvider.cs) · 集中创建共享 HTTP 客户端，同时保留社区请求与远程导入的超时策略差异。
- [`IModpackSourceResolver.cs`](IModpackSourceResolver.cs) · 查找或解析`I` 整合包来源。
- [`ModpackSourceResolver.cs`](ModpackSourceResolver.cs) · 查找或解析整合包来源。主要入口包括 `FetchFileInfoByIdAsync`。
- [`PostIconDecoder.cs`](PostIconDecoder.cs) · 实现帖子 `IconDecoder`，提供 `Decode` 等入口。
