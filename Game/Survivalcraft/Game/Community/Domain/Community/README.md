# 社区内容规则

描述内容筛选、文件规则、本地模组匹配和下载反馈数据。

## 文件说明

- [`CommunityDownloadFeedbackInfo.cs`](CommunityDownloadFeedbackInfo.cs) · 保存社区下载反馈信息。
- [`CommunityFileRules.cs`](CommunityFileRules.cs) · 定义社区文件规则。主要入口包括 `GetDownloadFileName`。
- [`CommunityFilters.cs`](CommunityFilters.cs) · 服务器文件类型协议枚举，值与 API 协议一致，仅限线协议层使用 （帖子/文件 API 模型、fileTypes 查询串、上传 TypeId/Type 字段）。
- [`CommunityLocalModMatchingRules.cs`](CommunityLocalModMatchingRules.cs) · 定义社区本地模组匹配规则。主要入口包括 `MatchesText`、`MatchesFileName`、`IsAnyMatchingFile`。
- [`CommunityModVersionSelector.cs`](CommunityModVersionSelector.cs) · 实现社区模组版本 `Selector`，提供 `FindBestMatch`、`CompareTo` 等入口。
- [`ModpackManifestParser.cs`](ModpackManifestParser.cs) · 解析整合包清单。主要入口包括 `Parse`。
- [`PostIconRules.cs`](PostIconRules.cs) · 定义帖子 `Icon`规则。主要入口包括 `GetRemoteIconUrl`、`NormalizeUrl`。
