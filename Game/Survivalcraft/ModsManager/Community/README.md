# 社区应用流程

协调社区服务器、界面通知、登录、下载安装和本地资源管理。

## 文件说明

- [`CommunityFramePump.cs`](CommunityFramePump.cs) · 在游戏帧中推进社区异步操作及其界面回调。
- [`CommunityServerManager.cs`](CommunityServerManager.cs) · 管理社区服务器。主要入口包括 `FromString`、`Clone`、`RestoreOriginalInfo`。
- [`CommunityToastManager.cs`](CommunityToastManager.cs) · 管理社区 `Toast`。主要入口包括 `DetachFromScreen`、`Show`、`Hide`。
- [`IRemoteImportHost.cs`](IRemoteImportHost.cs) · 约定`Remote` 导入 `Host`相关实现可供调用的接口。
- [`PlayedTimeTracker.cs`](PlayedTimeTracker.cs) · 实现`Played` 时间 `Tracker`，提供 `StopProject`、`StartProject`、`OnProjectXmlSaved` 等入口。
- [`RemoteImportManager.Request.cs`](RemoteImportManager.Request.cs) · 包含 `RemoteImportManager` 的`Request`功能实现。主要入口包括 `CreateRequest`、`ResolveType`。
- [`RemoteImportManager.cs`](RemoteImportManager.cs) · 管理`Remote` 导入。主要入口包括 `RegisterHost`、`UnregisterHost`、`OpenImportLinkDialog`。
- [`TransactionalFileReplacement.cs`](TransactionalFileReplacement.cs) · 实现`Transactional` 文件 `Replacement`，提供 `RecoverLeftoverBackups`、`Replace`、`OverwriteWithRollback` 等入口。

## 相关入口

- [社区数据与服务](../../Game/Community/README.md)

## 子目录

- [`Authentication/`](Authentication/) · 社区登录会话
- [`Community/`](Community/README.md) · 社区内容操作
- [`Downloads/`](Downloads/README.md) · 社区下载流程
- [`LocalResources/`](LocalResources/README.md) · 本地模组管理
- [`Modpacks/`](Modpacks/) · 社区整合包
- [`Settings/`](Settings/) · 社区模组设置
- [`Transfers/`](Transfers/README.md) · 下载队列与安装
