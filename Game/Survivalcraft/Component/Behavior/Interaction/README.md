# 生物交互行为

处理驱赶、坐骑控制、甩落骑乘者及召唤回应。

## 文件说明

- [`ComponentCattleDriveBehavior.cs`](ComponentCattleDriveBehavior.cs) · 实现驱赶牲畜的实体行为，由行为选择器按优先级调度。主要入口包括 `HearNoise`、`FadeDriveVector`、`CalculateDriveDirectionAndSpeed`。
- [`ComponentDumpRiderBehavior.cs`](ComponentDumpRiderBehavior.cs) · 实现甩下骑乘者的实体行为，由行为选择器按优先级调度。主要入口包括 `TransitionToRandomDumpingBehavior`、`RunAway`。
- [`ComponentSteedBehavior.cs`](ComponentSteedBehavior.cs) · 实现坐骑操控的实体行为，由行为选择器按优先级调度。主要入口包括 `FindNearbyRider`、`ProcessRidingOrders`。
- [`ComponentStubbornSteedBehavior.cs`](ComponentStubbornSteedBehavior.cs) · 实现不服从指令的坐骑的实体行为，由行为选择器按优先级调度。
- [`ComponentSummonBehavior.cs`](ComponentSummonBehavior.cs) · 实现`Summon`的实体行为，由行为选择器按优先级调度。主要入口包括 `FollowTarget`。
