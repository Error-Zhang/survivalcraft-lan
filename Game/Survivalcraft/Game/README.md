# 游戏入口与核心类型

包含游戏程序入口和方块定义、地形、镜头、战斗、世界数据等核心模块。

## 文件说明

- [`Program.cs`](Program.cs) · 注册窗口事件并串起游戏初始化、每帧更新与绘制。

## 相关入口

- [程序入口](Program.cs)
- [启动流程](../../../docs/Architecture.md)

## 子目录

- [`Blocks/`](Blocks/README.md) · 方块定义和绘制
- [`Cameras/`](Cameras/README.md) · 相机
- [`Combat/`](Combat/README.md) · 战斗与伤害
- [`Community/`](Community/README.md) · 社区数据与服务
- [`Content/`](Content/README.md) · 内容数据和校验
- [`Creatures/`](Creatures/README.md) · 生物与生成数据
- [`Diagnostics/`](Diagnostics/README.md) · 日志与诊断
- [`Electrics/`](Electrics/README.md) · 电路连接和存储数据
- [`Entities/`](Entities/README.md) · 实体引用和运行接口
- [`Furniture/`](Furniture/README.md) · 家具设计与几何
- [`Items/`](Items/README.md) · 物品与物品栏数据
- [`Particles/`](Particles/README.md) · 粒子特效
- [`Pathfinding/`](Pathfinding/README.md) · 寻路算法
- [`Players/`](Players/README.md) · 玩家状态与方块交互
- [`Rendering/`](Rendering/README.md) · 绘制辅助类型
- [`Simulation/`](Simulation/) · 游戏世界的随机种子策略
- [`Startup/`](Startup/) · 启动配置
- [`Terrain/`](Terrain/README.md) · 地形数据与生成
- [`UI/`](UI/README.md) · 界面共享类型和显示格式
- [`Worlds/`](Worlds/README.md) · 世界数据和设置
