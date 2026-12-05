# 生物行为

提供生物行为基类、行为选择器和群居、产卵等行为。

## 文件说明

- [`ComponentBehavior.cs`](ComponentBehavior.cs) · 实现的实体行为，由行为选择器按优先级调度。
- [`ComponentBehaviorSelector.cs`](ComponentBehaviorSelector.cs) · 在实体挂载的生物行为之间按优先级选出当前行为。
- [`ComponentHerdBehavior.cs`](ComponentHerdBehavior.cs) · 实现群居的实体行为，由行为选择器按优先级调度。主要入口包括 `CallNearbyCreaturesHelp`、`FindHerdCenter`。
- [`ComponentHowlBehavior.cs`](ComponentHowlBehavior.cs) · 实现嚎叫的实体行为，由行为选择器按优先级调度。
- [`ComponentLayEggBehavior.cs`](ComponentLayEggBehavior.cs) · 实现产卵的实体行为，由行为选择器按优先级调度。
- [`ComponentStareBehavior.cs`](ComponentStareBehavior.cs) · 实现注视的实体行为，由行为选择器按优先级调度。主要入口包括 `FindTarget`、`ScoreTarget`。
- [`IComponentEscapeBehavior.cs`](IComponentEscapeBehavior.cs) · 约定`Escape`行为组件提供的接口。

## 相关入口

- [行为选择器](ComponentBehaviorSelector.cs)

## 子目录

- [`Avoidance/`](Avoidance/README.md) · 躲避行为
- [`Feeding/`](Feeding/) · 觅食行为
- [`Interaction/`](Interaction/README.md) · 生物交互行为
- [`Navigation/`](Navigation/README.md) · 自主移动行为
- [`Targeting/`](Targeting/) · 选择与追逐目标
