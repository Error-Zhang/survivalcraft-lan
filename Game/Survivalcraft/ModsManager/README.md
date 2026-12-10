# 模组运行支持

扫描和加载模组资源、程序集与钩子，并提供设置、脚本与社区支持。

## 文件说明

- [`FastDebugModEntity.cs`](FastDebugModEntity.cs) · 实现`Fast` 调试模组 `Entity`，提供 `InitResources`、`ReadDirResources`、`CombineContent` 等入口。
- [`ModAssemblyImage.cs`](ModAssemblyImage.cs) · 模组程序集在进入 CLR 之前的内存镜像。
- [`ModDisableReason.cs`](ModDisableReason.cs) · 定义模组 `DisableReason`可用的枚举选项，包括 `Unknown`、`Manually`、`NoModInfo`、`DependencyError`、`Duplicated`、`InvalidPackageName`。
- [`ModEntity.cs`](ModEntity.cs) · 表示一个模组包，并管理它的资源、程序集和加载状态。
- [`ModInfo.cs`](ModInfo.cs) · 描述模组标识、版本、依赖和展示信息。
- [`ModLoader.cs`](ModLoader.cs) · 声明模组可重写的初始化入口和游戏事件钩子。
- [`ModCatalogState.cs`](ModCatalogState.cs) · 持有全部模组和已生效模组目录，对外提供只读视图，排序、重建和移除通过管理器入口完成。
- [`ModsManager.cs`](ModsManager.cs) · 负责模组发现、依赖顺序、初始化、资源合并和钩子调度。

## 相关入口

- [模组管理](ModsManager.cs)
- [模组钩子](ModLoader.cs)

## 子目录

- [`BuiltIn/`](BuiltIn/) · 内置模组
- [`Community/`](Community/README.md) · 社区应用流程
- [`Content/`](Content/) · 模组内容读取
- [`Platform/`](Platform/) · 模组平台接入
- [`Scripting/`](Scripting/) · JavaScript 模组
- [`Settings/`](Settings/README.md) · 模组设置解析
