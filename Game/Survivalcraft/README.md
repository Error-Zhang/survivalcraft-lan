# 共享游戏本体

包含跨平台游戏逻辑、UI、模组支持和内置资源。各平台项目通过 `Survivalcraft.props` 引入共享 C# 源码。

## 文件说明

- [`Survivalcraft.csproj`](Survivalcraft.csproj) · 通用 .NET 游戏项目，引用共享实体系统。
- [`Survivalcraft.props`](Survivalcraft.props) · 共享编译设置，声明游戏程序集、依赖包及所有平台共享的源码通配符。
- [`init.js`](init.js) · 初始化 JavaScript 模组环境，导入游戏命名空间并暴露事件处理列表。

## 相关入口

- [程序入口](Game/Program.cs)
- [架构文档](../../docs/Architecture.md)

## 子目录

- [`Animation/`](Animation/README.md) · 生物动画
- [`Block/`](Block/README.md) · 方块类型
- [`Component/`](Component/README.md) · 实体组件
- [`Content/`](Content/README.md) · 内置内容源文件
- [`ContentProvider/`](ContentProvider/README.md) · 外部内容提供器
- [`Dialog/`](Dialog/README.md) · 对话框
- [`ElectricElement/`](ElectricElement/README.md) · 电路元件
- [`Game/`](Game/README.md) · 游戏入口与核心类型
- [`IContentReader/`](IContentReader/README.md) · 资源读取器
- [`Managers/`](Managers/README.md) · 游戏管理器
- [`ModsManager/`](ModsManager/README.md) · 模组运行支持
- [`Properties/`](Properties/) · 共享项目元数据
- [`Screen/`](Screen/README.md) · 全屏界面
- [`Subsystem/`](Subsystem/README.md) · 游戏世界子系统
- [`Widget/`](Widget/README.md) · 界面控件
