# 世界数据和设置

存放新世界默认值、存档信息、世界设置和调色板，以及季节、时间和降水相关类型。

## 文件说明

- [`EnvironmentBehaviorMode.cs`](../../../Survivalcraft.Simulation/Worlds/EnvironmentBehaviorMode.cs) · 定义 `Environment` 行为可用的模式，包括 `Living`、`Static`。
- [`GameMode.cs`](../../../Survivalcraft.Simulation/Worlds/GameMode.cs) · 定义游戏可用的模式，包括 `Creative`、`Harmless`、`Survival`、`Challenging`、`Cruel`、`Adventure`。
- [`NewWorldDefaults.cs`](NewWorldDefaults.cs) · 读取内置新世界设置与调色板，并应用到新世界。
- [`PrecipitationShaftInfo.cs`](PrecipitationShaftInfo.cs) · 保存降水柱信息。
- [`PrecipitationType.cs`](PrecipitationType.cs) · 定义`Precipitation`可用的枚举选项，包括 `Rain`、`Snow`。
- [`Season.cs`](../../../Survivalcraft.Simulation/Worlds/Season.cs) · 定义季节可用的枚举选项，包括 `Summer`、`Autumn`、`Winter`、`Spring`。
- [`StartingPositionMode.cs`](../../../Survivalcraft.Simulation/Worlds/StartingPositionMode.cs) · 定义 `StartingPosition` 可用的模式，包括 `Easy`、`Medium`、`Hard`。
- [`TimeOfDayMode.cs`](../../../Survivalcraft.Simulation/Worlds/TimeOfDayMode.cs) · 定义昼夜时间可用的模式，包括 `Changing`、`Day`、`Night`、`Sunrise`、`Sunset`。
- [`TreeType.cs`](../../../Survivalcraft.Simulation/Worlds/TreeType.cs) · 定义`Tree`可用的枚举选项，包括 `Oak`、`Birch`、`Spruce`、`TallSpruce`、`Mimosa`、`Poplar`。
- [`WorldTerrainRules.cs`](../../../Survivalcraft.Simulation/Worlds/WorldTerrainRules.cs) · 保存地形生成、海平面和气候采样参数。
- [`WorldGameplayRules.cs`](../../../Survivalcraft.Simulation/Worlds/WorldGameplayRules.cs) · 保存游戏模式、生存机制、友伤和出生规则。
- [`WorldEnvironmentRules.cs`](../../../Survivalcraft.Simulation/Worlds/WorldEnvironmentRules.cs) · 保存天气、昼夜和季节规则。
- [`WorldIdentity.cs`](../../../Survivalcraft.Simulation/Worlds/WorldIdentity.cs) · 保存世界名称和种子身份。
- [`WorldSessionRules.cs`](../../../Survivalcraft.Simulation/Worlds/WorldSessionRules.cs) · 保存联机容量、密码、服务端和出生点配置。
- [`WorldContentSettings.cs`](../../../Survivalcraft.Simulation/Worlds/WorldContentSettings.cs) · 保存方块贴图和内容过滤配置。
- [`WorldPaletteData.cs`](../../../Survivalcraft.Simulation/Worlds/WorldPaletteData.cs) · 保存纯颜色数组和名称校验规则。
- [`WorldSettingsSerializer.cs`](WorldSettingsSerializer.cs) · 转换 Simulation 世界数据和游戏存档字段。
- [`TerrainGenerationMode.cs`](../../../Survivalcraft.Simulation/Worlds/TerrainGenerationMode.cs) · 定义地形生成模式。
- [`WorldTimeCalculator.cs`](../../../Survivalcraft.Simulation/Worlds/WorldTimeCalculator.cs) · 提供无状态的昼夜相位和世界日计算。
- [`WorldSeasonCalculator.cs`](../../../Survivalcraft.Simulation/Worlds/WorldSeasonCalculator.cs) · 提供无状态的季节边界和季节时间计算。
- [`WorldInfo.cs`](WorldInfo.cs) · 存放世界目录、大小、最后保存时间及设置，供存档列表使用。
- [`WorldItem.cs`](WorldItem.cs) · 定义世界中掉落物和投射物共用的位置、速度、寿命和来源等状态。
- [`WorldPalette.cs`](WorldPalette.cs) · 保存当前存档的染色颜色和颜色名称。
- [`WorldSettings.cs`](WorldSettings.cs) · 组合 Simulation 规则对象和 Game 资源配置，负责与存档字段相互转换。

## 相关入口

- [世界配置](../../Content/Config/Worlds/README.md)
