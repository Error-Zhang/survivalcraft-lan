# 社区基础设施

提供任务槽、下载缓存文件及 HTTP、存储和其他集成实现。

## 文件说明

- [`CommunityDownloadCacheFile.cs`](CommunityDownloadCacheFile.cs) · 实现社区下载缓存文件，提供 `TryDelete`、`TryReadMetadata`、`WriteMetadata` 等入口。
- [`TaskSlot.cs`](TaskSlot.cs) · 单槽后台任务生命周期，requestId 防陈旧 + 失察任务观察。

## 子目录

- [`Http/`](Http/README.md) · 社区 HTTP 接入
- [`Integration/`](Integration/README.md) · 社区流程集成
- [`Modpacks/`](Modpacks/) · 整合包本地文件
- [`Persistence/`](Persistence/README.md) · 社区本地存储
