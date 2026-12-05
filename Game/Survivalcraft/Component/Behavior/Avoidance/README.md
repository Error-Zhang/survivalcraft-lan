# 躲避行为

处理动物避火、避人、离开危险或脱离不适宜环境时的行为。

## 文件说明

- [`ComponentAvoidFireBehavior.cs`](ComponentAvoidFireBehavior.cs) · 实现避火的实体行为，由行为选择器按优先级调度。主要入口包括 `FindTarget`、`ScoreTarget`。
- [`ComponentAvoidPlayerBehavior.cs`](ComponentAvoidPlayerBehavior.cs) · 实现避开玩家的实体行为，由行为选择器按优先级调度。主要入口包括 `SetImportanceLevel`、`FindTarget`、`ScoreTarget`。
- [`ComponentFishOutOfWaterBehavior.cs`](ComponentFishOutOfWaterBehavior.cs) · 实现鱼类离水的实体行为，由行为选择器按优先级调度。主要入口包括 `IsOutOfWater`、`FindDestination`。
- [`ComponentFlyAwayBehavior.cs`](ComponentFlyAwayBehavior.cs) · 实现飞离危险的实体行为，由行为选择器按优先级调度。主要入口包括 `HearNoise`、`ScanForDanger`、`FindSafePlace`。
- [`ComponentMoveAwayBehavior.cs`](ComponentMoveAwayBehavior.cs) · 实现远离威胁的实体行为，由行为选择器按优先级调度。
- [`ComponentRunAwayBehavior.cs`](ComponentRunAwayBehavior.cs) · 实现奔逃的实体行为，由行为选择器按优先级调度。主要入口包括 `RunAwayFrom`、`HearNoise`、`FindSafePlace`。
- [`ComponentSwimAwayBehavior.cs`](ComponentSwimAwayBehavior.cs) · 实现游离危险的实体行为，由行为选择器按优先级调度。主要入口包括 `SwimAwayFrom`、`FindSafePlace`、`ScoreSafePlace`。
