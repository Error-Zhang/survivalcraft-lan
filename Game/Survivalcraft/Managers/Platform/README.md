# 平台服务

处理剪贴板、硬件信息、屏幕分辨率、VR、浏览器及 Windows 注册表。

## 文件说明

- [`ClipboardManager.cs`](ClipboardManager.cs) · 管理`Clipboard`。
- [`HardwareManager.cs`](HardwareManager.cs) · 管理`Hardware`。主要入口包括 `Vibrate`。
- [`ScreenResolutionManager.cs`](ScreenResolutionManager.cs) · 管理页面分辨率。
- [`VrManager.cs`](VrManager.cs) · 管理VR。主要入口包括 `SetBackend`、`StartVr`、`StopVr`。
- [`WebBrowserManager.cs`](WebBrowserManager.cs) · 管理`Web` 浏览器。主要入口包括 `LaunchBrowser`。
- [`WindowsRegisterManager.cs`](WindowsRegisterManager.cs) · 管理Windows注册。主要入口包括 `RegisterFileType`。
