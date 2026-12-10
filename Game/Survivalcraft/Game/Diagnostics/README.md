# 日志与诊断

包含日志记录、调试信息、性能剖析及开发菜单使用的特性。

## 文件说明

- [`DebugInfo.cs`](DebugInfo.cs) · 保存调试信息。
- [`DebugItemAttribute.cs`](DebugItemAttribute.cs) · 标注调试物品相关代码。
- [`DebugItemsContainerAttribute.cs`](DebugItemsContainerAttribute.cs) · 标注调试物品 `Container`相关代码。
- [`DebugMenuItemAttribute.cs`](DebugMenuItemAttribute.cs) · 标注调试 `Menu` 物品相关代码。
- [`DebugMultiplayer.cs`](DebugMultiplayer.cs) · 保存联机调试功能使用的配置和状态。
- [`FloatListDebugMenuItemAttribute.cs`](FloatListDebugMenuItemAttribute.cs) · 标注`Float` 列表调试 `Menu` 物品相关代码。
- [`GameLogSink.cs`](GameLogSink.cs) · 接收游戏日志，供进程内记录和日志界面使用。
- 性能剖析器已下沉到 `Engine.Core` 的 `Diagnostics/Profiler.cs`，游戏诊断目录只保留游戏层调试菜单和日志适配。
