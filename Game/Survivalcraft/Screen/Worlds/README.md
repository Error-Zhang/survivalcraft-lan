# 世界管理页面

用于选择、新建和修改世界，以及设置世界选项。

## 文件说明

- [`IWorldOptionsScreen.cs`](IWorldOptionsScreen.cs) · 模组调整世界设置的界面需要继承该接口。
- [`ModifyWorldScreen.cs`](ModifyWorldScreen.cs) · 构建修改世界页面并处理界面事件。主要入口包括 `Enter`、`CompareValueDictionaries`。
- [`NewWorldScreen.cs`](NewWorldScreen.cs) · 构建新世界页面并处理界面事件。主要入口包括 `Enter`。
- [`PlayScreen.cs`](PlayScreen.cs) · 构建世界选择页面并处理界面事件。主要入口包括 `OnWorldsListWidgetItemClicked`、`WorldInfoWidget`、`Enter`。
- [`WorldOptionsScreen.cs`](WorldOptionsScreen.cs) · 构建世界选项页面并处理界面事件。主要入口包括 `FormatOffset`、`Enter`、`Leave`。
