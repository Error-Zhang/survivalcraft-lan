# 字体管理与定位

管理游戏字体，并按平台定位可用的系统字体。

## 文件说明

- [`FontLocator.Android.cs`](FontLocator.Android.cs) · 提供Android平台的字体定位实现。主要入口包括 `Discover`。
- [`FontLocator.Browser.cs`](FontLocator.Browser.cs) · 提供浏览器平台的字体定位实现。主要入口包括 `Discover`、`ScanLocalFontsAsync`。
- [`FontLocator.Linux.cs`](FontLocator.Linux.cs) · 提供Linux平台的字体定位实现。主要入口包括 `Discover`。
- [`FontLocator.None.cs`](FontLocator.None.cs) · 提供无平台字体定位实现时的字体定位实现。主要入口包括 `Discover`。
- [`FontLocator.Windows.cs`](FontLocator.Windows.cs) · 提供Windows平台的字体定位实现。主要入口包括 `Discover`。
- [`FontManager.cs`](FontManager.cs) · 矢量字体链管理（spec §4），默认链/等宽链的构建与热重建、位图回退字体、用户字体导入。

## 相关入口

- [字体管理](FontManager.cs)
