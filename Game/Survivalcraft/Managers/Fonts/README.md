# 字体管理与定位

管理游戏字体。平台字体定位实现位于 `Platforms/<平台>/Engine/Fonts/`，共享字体资源位于 `Engine/Runtime/Media/SystemFonts/`。

## 文件说明

- [`FontManager.cs`](FontManager.cs) · 矢量字体链管理（spec §4），默认链/等宽链的构建与热重建、位图回退字体、用户字体导入。

## 相关入口

- [字体管理](FontManager.cs)
