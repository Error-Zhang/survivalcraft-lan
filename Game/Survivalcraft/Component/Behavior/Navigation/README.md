# 自主移动行为

包含步行、飞行、游动、环顾和水生动物换气时的行为。

## 文件说明

- [`ComponentCetaceanBreatheBehavior.cs`](ComponentCetaceanBreatheBehavior.cs) · 实现鲸类浮出水面换气的实体行为，由行为选择器按优先级调度。主要入口包括 `FindSurfaceDestination`。
- [`ComponentFlyAroundBehavior.cs`](ComponentFlyAroundBehavior.cs) · 实现四处飞行的实体行为，由行为选择器按优先级调度。主要入口包括 `EstimateHeight`。
- [`ComponentLookAroundBehavior.cs`](ComponentLookAroundBehavior.cs) · 实现环顾的实体行为，由行为选择器按优先级调度。
- [`ComponentSwimAroundBehavior.cs`](ComponentSwimAroundBehavior.cs) · 实现四处游动的实体行为，由行为选择器按优先级调度。主要入口包括 `FindDestination`。
- [`ComponentWalkAroundBehavior.cs`](ComponentWalkAroundBehavior.cs) · 实现四处走动的实体行为，由行为选择器按优先级调度。主要入口包括 `FindDestination`、`ScoreDestination`。
