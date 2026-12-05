# 游戏世界子系统

存放挂载到世界 Project 的运行服务。根目录包含游戏信息、时间、更新和电路系统等通用入口。

## 文件说明

- [`SubsystemElectricity.cs`](SubsystemElectricity.cs) · 构建电路连接、排定仿真更新并保存需要持久化的电压。
- [`SubsystemGameInfo.cs`](SubsystemGameInfo.cs) · 负责世界内的世界运行信息，子系统模板为 `GameInfo`。主要入口包括 `GetActiveExternalContent`。
- [`SubsystemTime.cs`](SubsystemTime.cs) · 负责世界内的时间，子系统模板为 `Time`。主要入口包括 `CalculateGameTimeDalta`、`IsAllPlayerLivingSleeping`、`NextFrame`。
- [`SubsystemUpdate.cs`](SubsystemUpdate.cs) · 集中运行已注册实体组件与子系统的更新逻辑。
- [`SubsystemUsedMods.cs`](SubsystemUsedMods.cs) · 负责世界内的存档使用的模组，子系统模板为 `UsedMods`。

## 相关入口

- [子系统模板](../Content/Config/Subsystems/README.md)

## 子目录

- [`Audio/`](Audio/) · 世界音频子系统
- [`BlockBehavior/`](BlockBehavior/) · 方块行为
- [`Blocks/`](Blocks/README.md) · 世界方块服务
- [`Combat/`](Combat/) · 爆炸与投射物
- [`Entities/`](Entities/README.md) · 实体模拟服务
- [`Environment/`](Environment/) · 世界环境子系统
- [`Items/`](Items/) · 物品运行服务
- [`Players/`](Players/) · 玩家管理子系统
- [`Rendering/`](Rendering/README.md) · 世界渲染子系统
- [`Terrain/`](Terrain/) · 世界地形子系统
