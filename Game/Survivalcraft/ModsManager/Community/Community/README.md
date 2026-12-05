# 社区内容操作

组织社区目录浏览、详情、推荐与帖子等功能的调用流程。

## 文件说明

- [`CommunityManager.Browse.cs`](CommunityManager.Browse.cs) · 加载社区帖子列表、用户帖子和分页浏览结果。
- [`CommunityManager.Catalog.cs`](CommunityManager.Catalog.cs) · 加载可用的版本目录，并匹配当前游戏或 API 版本。
- [`CommunityManager.Details.cs`](CommunityManager.Details.cs) · 请求并加载社区帖子详情。
- [`CommunityManager.Featured.cs`](CommunityManager.Featured.cs) · 加载社区推荐内容。
- [`CommunityManager.Score.cs`](CommunityManager.Score.cs) · 提交玩家对社区内容的评分。
- [`CommunityManager.Uploads.cs`](CommunityManager.Uploads.cs) · 加载当前用户发布的内容列表。
- [`CommunityManager.cs`](CommunityManager.cs) · 为帖子、推荐、详情、评分和版本等社区操作提供统一入口。
- [`PostQueryBuilder.cs`](PostQueryBuilder.cs) · 根据筛选与排序条件组装社区帖子查询参数。
- [`ReviewSubmissionHandler.cs`](ReviewSubmissionHandler.cs) · 在登录检查后提交评价，更新本地缓存并显示结果。
- [`VersionCatalogCache.cs`](VersionCatalogCache.cs) · 缓存各社区页面共用的版本目录、游戏版本映射和 API 匹配结果。
