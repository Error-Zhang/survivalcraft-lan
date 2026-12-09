# 游戏管理器

提供世界加载、资源访问、界面调度等全局服务。

## 子目录

- [`Audio/`](Audio/) · 全局音频管理
- [`Blocks/`](Blocks/README.md) · 方块注册、配方与贴图
- [`Community/`](Community/) · 社区入口服务
- [`Content/`](Content/README.md) · 资源与外部内容管理
- [`Diagnostics/`](Diagnostics/) · 异常与性能管理
- [`FontManager.cs`](FontManager.cs) · 字体链和用户字体管理。平台定位实现位于 `Platforms/<平台>/Engine/Fonts/`。
- [`Online/`](Online/) · 联网与用户服务
- [`VrManager.cs`](VrManager.cs) · 游戏侧 VR 服务。剪贴板、浏览器、文件关联和网络探测由 `Engine.Core` 契约提供。
- [`Rendering/`](Rendering/) · 全局绘制管理
- [`UI/`](UI/README.md) · 界面管理
- [`Worlds/`](Worlds/README.md) · 当前世界的运行、存档和模板管理
