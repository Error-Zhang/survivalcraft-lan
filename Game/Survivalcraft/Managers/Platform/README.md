# 平台服务

处理游戏侧的 VR 服务。剪贴板、浏览器、文件关联和网络探测由引擎 Core 契约提供，平台宿主在 `Platforms/` 注册具体实现。

## 文件说明

- [`VrManager.cs`](VrManager.cs) · 管理VR。主要入口包括 `SetBackend`、`StartVr`、`StopVr`。

## 引擎契约

- [剪贴板](../../../Engine/Foundations/Core/Platform/ClipboardManager.cs)
- [浏览器](../../../Engine/Foundations/Core/Platform/WebBrowserManager.cs)
- [文件关联](../../../Engine/Foundations/Core/Platform/FileAssociations.cs)
- [网络探测](../../../Engine/Foundations/Core/Platform/NetworkConnectivity.cs)
