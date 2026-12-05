# 游戏内参考页面

展示帮助主题、生物图鉴和合成配方手册。

## 文件说明

- [`BestiaryDescriptionScreen.cs`](BestiaryDescriptionScreen.cs) · 构建生物图鉴详情页面并处理界面事件。主要入口包括 `Enter`、`UpdateCreatureProperties`。
- [`BestiaryScreen.cs`](BestiaryScreen.cs) · 构建生物图鉴页面并处理界面事件。主要入口包括 `OnCreaturesListItemClicked`、`Enter`、`SetupBestiaryModelWidget`。
- [`HelpScreen.cs`](HelpScreen.cs) · 构建帮助主题列表页面并处理界面事件。主要入口包括 `OnTopicsListItemClicked`、`Enter`、`Leave`。
- [`HelpTopicScreen.cs`](HelpTopicScreen.cs) · 构建帮助主题正文页面并处理界面事件。主要入口包括 `Enter`。
- [`RecipaediaDescriptionScreen.cs`](RecipaediaDescriptionScreen.cs) · 构建合成手册条目详情页面并处理界面事件。主要入口包括 `Enter`、`GetBlockProperties`、`UpdateBlockProperties`。
- [`RecipaediaRecipesScreen.cs`](RecipaediaRecipesScreen.cs) · 构建合成手册配方列表页面并处理界面事件。主要入口包括 `Enter`。
- [`RecipaediaScreen.cs`](RecipaediaScreen.cs) · 构建合成手册页面并处理界面事件。主要入口包括 `OnBlocksListItemClicked`、`Enter`、`PopulateBlocksList`。
