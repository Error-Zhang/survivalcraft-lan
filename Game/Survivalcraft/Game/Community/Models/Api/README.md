# 社区 API 模型

描述接口响应封装以及请求和响应中的登录、帖子、文件和版本数据。

## 文件说明

- [`ApiEnvelope.cs`](ApiEnvelope.cs) · 社区 API 的 {code, data, msg} 标准信封。
- [`AuthModels.cs`](AuthModels.cs) · 定义认证数据模型。包含 `LoginResponse`、`LoginData`、`StoredCredential`、`UserData`。
- [`CommunityModels.cs`](CommunityModels.cs) · 定义社区数据模型。包含 `BasicApiResponse`、`PostsResponse`、`PostsData`、`VersionListResponse`。
- [`FilePublishedModels.cs`](FilePublishedModels.cs) · 定义文件已发布内容数据模型。包含 `FilePublishedResponse`、`FilePublishedData`、`FilePublishedPost`。
- [`PlayedTimeModels.cs`](PlayedTimeModels.cs) · 定义`Played` 时间数据模型。包含 `ModPlayRecordRequest`、`ModPlayRecordItem`、`ModPlayRecordResponse`、`ModPlayRecordResult`。
- [`PostModels.cs`](PostModels.cs) · 定义帖子数据模型。包含 `PostItem`、`PostScoreItem`、`PostCreator`、`PostVersionItem`。
- [`UploadModels.cs`](UploadModels.cs) · 定义上传数据模型。包含 `UpyunCredentialsRequest`、`UpyunCredentialsResponse`、`UpyunCredentials`、`UpyunUploadResponse`。
