# 生物与生成数据

包含图鉴条目、生物分类、呼吸模式、生成区块及实体生成信息。

## 文件说明

- [`BestiaryCreatureInfo.cs`](BestiaryCreatureInfo.cs) · 保存图鉴使用的生物名称、分类、模型和能力数据。
- [`BreathingMode.cs`](BreathingMode.cs) · 定义`Breathing`可用的模式，包括 `Air`、`Water`。
- [`CreatureCategory.cs`](CreatureCategory.cs) · 定义生物 `Category`可用的枚举选项，包括 `LandPredator`、`LandOther`、`WaterPredator`、`WaterOther`、`Bird`。
- [`SpawnChunk.cs`](SpawnChunk.cs) · 记录区块的实体生成和恢复状态。
- [`SpawnEntityData.cs`](SpawnEntityData.cs) · 保存待生成或待恢复实体的定位与模板相关数据。
- [`SpawnLocationType.cs`](SpawnLocationType.cs) · 定义生成 `Location`可用的枚举选项，包括 `Surface`、`Cave`、`Water`。
