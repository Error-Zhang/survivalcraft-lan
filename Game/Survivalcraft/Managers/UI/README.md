# 界面管理

管理页面切换、对话框、截图、设置和界面字符串。

## 文件说明

- [`DialogsManager.cs`](DialogsManager.cs) · 将对话框挂载到控件树并管理显示、隐藏与动画。
- [`KeyCompatibleGroupsManager.cs`](KeyCompatibleGroupsManager.cs) · 管理`KeyCompatibleGroups`。主要入口包括 `KeyCompatibleGroup`、`AddKey`、`AddKeys`。
- [`ScreenCaptureManager.cs`](ScreenCaptureManager.cs) · 管理页面 `Capture`。主要入口包括 `Run`、`CapturePhoto`、`Capture`。
- [`ScreensManager.cs`](ScreensManager.cs) · 注册、切换和绘制全屏界面，处理界面之间的过渡。
- [`SettingsManager.cs`](SettingsManager.cs) · 加载、应用和保存客户端设置。
- [`StringsManager.cs`](StringsManager.cs) · 管理文本字符串。主要入口包括 `GetString`、`LoadStrings`。

## 相关入口

- [页面管理](ScreensManager.cs)
- [对话框管理](DialogsManager.cs)
