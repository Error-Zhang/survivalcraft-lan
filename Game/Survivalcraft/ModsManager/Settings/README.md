# 模组设置解析

定义模组设置项，解析配置、处理本地化并建立对应的控件。

## 文件说明

- [`ModSettingElement.cs`](ModSettingElement.cs) · 定义模组设置元件。包含 `ModSettingElement`、`ModSettingPage`、`ModSettingItem`、`ModSettingSeparator`。
- [`ModSettingItemWidgetFactory.cs`](ModSettingItemWidgetFactory.cs) · 按 descriptor.WidgetType 实例化 IModSettingItemWidget。
- [`ModSettingLocalizer.cs`](ModSettingLocalizer.cs) · 设置文案三档解析 + enum 成员名解析。
- [`ModSettingsManager.cs`](ModSettingsManager.cs) · 管理模组设置。主要入口包括 `LoadModSettings`、`SaveModSettings`、`TryGet`。
- [`ModSettingsParser.cs`](ModSettingsParser.cs) · JSON → 设置描述符。
