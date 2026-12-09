# 模组设置解析

定义模组设置项，解析配置、处理本地化并建立对应的控件。

## 文件说明

- [`ModSettingElement.cs`](ModSettingElement.cs) · 定义模组设置元件。包含 `ModSettingElement`、`ModSettingPage`、`ModSettingItem`、`ModSettingSeparator`。
- [`ModSettingItemWidgetFactory.cs`](ModSettingItemWidgetFactory.cs) · 按编辑器能力实例化 IModSettingItemWidget。
- [`ModSettingLocalizer.cs`](ModSettingLocalizer.cs) · 设置文案三档解析 + enum 成员名解析。
- [`ModSettingsManager.cs`](ModSettingsManager.cs) · 管理模组设置。主要入口包括 `LoadModSettings`、`SaveModSettings`、`TryGet`。
- [`ModSettingsValueStore.cs`](ModSettingsValueStore.cs) · 保存数据驱动设置的运行时值。
- [`ModInputMappingStore.cs`](ModInputMappingStore.cs) · 保存键盘、手柄和相机映射。
- [`ModSettingsPersistence.cs`](ModSettingsPersistence.cs) · 读写数据驱动设置的 XML 节点。
- [`ModSettingsNotifications.cs`](ModSettingsNotifications.cs) · 分发设置变更事件和 Loader 回调。
- [`ModSettingsParser.cs`](ModSettingsParser.cs) · JSON → 设置描述符。
