# 世界数据和设置

存放新世界默认值、存档信息、世界设置和调色板，以及季节、时间和降水相关类型。

## 文件说明

- [`Simulation/Worlds/EnvironmentBehaviorMode.cs`](../../../Survivalcraft.Simulation/Worlds/EnvironmentBehaviorMode.cs) · 定义`Environment` 行为可用的模式，包括 `Living`、`Static`。
- [`GameMode.cs`](../../../Survivalcraft.Simulation/Worlds/GameMode.cs) · 定义游戏可用的模式，包括 `Creative`、`Harmless`、`Survival`、`Challenging`、`Cruel`、`Adventure`。
- [`NewWorldDefaults.cs`](NewWorldDefaults.cs) · 读取内置新世界设置与调色板，并应用到新世界。
- [`PrecipitationShaftInfo.cs`](PrecipitationShaftInfo.cs) · 保存降水柱信息。
- [`PrecipitationType.cs`](PrecipitationType.cs) · 定义`Precipitation`可用的枚举选项，包括 `Rain`、`Snow`。
- [`Season.cs`](../../../Survivalcraft.Simulation/Worlds/Season.cs) · 定义季节可用的枚举选项，包括 `Summer`、`Autumn`、`Winter`、`Spring`。
- [`Simulation/Worlds/StartingPositionMode.cs`](../../../Survivalcraft.Simulation/Worlds/StartingPositionMode.cs) · 定义`StartingPosition`可用的模式，包括 `Easy`、`Medium`、`Hard`。
- [`Simulation/Worlds/TimeOfDayMode.cs`](../../../Survivalcraft.Simulation/Worlds/TimeOfDayMode.cs) · 定义昼夜时间可用的模式，包括 `Changing`、`Day`、`Night`、`Sunrise`、`Sunset`。
- [`TreeType.cs`](../../../Survivalcraft.Simulation/Worlds/TreeType.cs) · 定义`Tree`可用的枚举选项，包括 `Oak`、`Birch`、`Spruce`、`TallSpruce`、`Mimosa`、`Poplar`。
- [`WorldTerrainRules.cs`](../../../Survivalcraft.Simulation/Worlds/WorldTerrainRules.cs) · 保存地形生成、海平面和气候采样参数。
- [`WorldInfo.cs`](WorldInfo.cs) · 存放世界目录、大小、最后保存时间及设置，供存档列表使用。
- [`WorldItem.cs`](WorldItem.cs) · 定义世界中掉落物和投射物共用的位置、速度、寿命和来源等状态。
- [`WorldPalette.cs`](WorldPalette.cs) · 保存当前存档的染色颜色和颜色名称。
- [`WorldSettings.cs`](WorldSettings.cs) · 保存世界名称、模式、地形、环境及联机等设置，负责与存档字段相互转换。

## 相关入口

- [世界配置](../../Content/Config/Worlds/README.md)
