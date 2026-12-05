# 全屏界面

包含页面基类和布局类型，各功能页面按使用场景组织。

## 文件说明

- [`Screen.cs`](Screen.cs) · 提供全屏页面的基本生命周期和过渡接口。
- [`ScreenLayout.cs`](ScreenLayout.cs) · 定义页面布局可用的枚举选项，包括 `Single`、`DoubleVertical`、`DoubleHorizontal`、`DoubleOpposite`、`TripleVertical`、`TripleHorizontal`。
- [`ScreenshotSize.cs`](ScreenshotSize.cs) · 定义`Screenshot`可用的枚举选项，包括 `ScreenSize`、`FullHD`、`Custom`。

## 相关入口

- [页面基类](Screen.cs)
- [页面布局](../Content/Config/UI/Screens/README.md)

## 子目录

- [`Community/`](Community/README.md) · 社区页面
- [`Content/`](Content/) · 外部内容页面
- [`Game/`](Game/) · 游戏内页面
- [`Loading/`](Loading/) · 加载页面
- [`MainMenu/`](MainMenu/) · 主菜单与账号
- [`Mods/`](Mods/) · 模组管理页面
- [`OriginalCommunity/`](OriginalCommunity/README.md) · 原版社区界面
- [`Players/`](Players/) · 玩家与联机页面
- [`Reference/`](Reference/README.md) · 游戏内参考页面
- [`Settings/`](Settings/README.md) · 游戏设置页面
- [`Shared/`](Shared/) · 共享页面展示逻辑
- [`Worlds/`](Worlds/README.md) · 世界管理页面
