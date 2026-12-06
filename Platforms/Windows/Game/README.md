# Windows 游戏项目

负责 Windows 桌面端构建、资源打包和原生依赖分发。资源校验与联机模组发布入口定义在项目文件中。

## 文件说明

- [`Launch Game 启动游戏.bat`](Launch%20Game%20%E5%90%AF%E5%8A%A8%E6%B8%B8%E6%88%8F.bat) · 从 Windows 安装目录启动游戏。
- [`Survivalcraft.Windows.csproj`](Survivalcraft.Windows.csproj) · 配置 Windows 桌面程序、内容资源校验与随包模组。
- [`icon.ico`](icon.ico) · Windows 游戏可执行文件使用的应用图标。

## 相关入口

- [项目文件](Survivalcraft.Windows.csproj)
- [Windows 构建与测试](../../../docs/Development.md)

## 子目录

- [`Properties/`](Properties/) · Windows 应用与调试配置
- [`runtimes/`](runtimes/) · Windows 原生运行库
