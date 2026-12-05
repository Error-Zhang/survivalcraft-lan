# 实体移动

包含实体碰撞体、移动、寻路引导、船只和骑乘组件。

## 文件说明

- [`ComponentBoat.cs`](ComponentBoat.cs) · 提供船组件，挂载模板为 `Boat`。主要入口包括 `Injure`。
- [`ComponentBody.cs`](ComponentBody.cs) · 维护实体位置、速度、碰撞体以及与地形和其他实体的物理接触。
- [`ComponentLocomotion.cs`](ComponentLocomotion.cs) · 提供移动控制组件，挂载模板为 `Locomotion`。主要入口包括 `ApplyHammerStun`、`AdvanceStunTimers`、`AdvanceHammerStun`。
- [`ComponentMount.cs`](ComponentMount.cs) · 提供坐骑组件，挂载模板为 `Mount`。
- [`ComponentPathfinding.cs`](ComponentPathfinding.cs) · 提供寻路组件，挂载模板为 `Pathfinding`。主要入口包括 `SetDestination`。
- [`ComponentPilot.cs`](ComponentPilot.cs) · 提供移动引导组件，挂载模板为 `Pilot`。主要入口包括 `SetDestination`、`ShouldAvoidBlock`、`IsTerrainSafeToGo`。
- [`ComponentRider.cs`](ComponentRider.cs) · 提供骑乘者组件，挂载模板为 `Rider`。主要入口包括 `FindNearestMount`、`StartMounting`、`StartDismounting`。
