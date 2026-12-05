# 实体模拟服务

管理物理实体、生物生成、实体名称、寻路和区块生成数据。

## 文件说明

- [`SubsystemBodies.cs`](SubsystemBodies.cs) · 负责世界内的物理实体，子系统模板为 `Bodies`。主要入口包括 `FindBodiesAroundPoint`、`FindBodiesInArea`、`Raycast`。
- [`SubsystemCreatureSpawn.cs`](SubsystemCreatureSpawn.cs) · 负责世界内的生物生成，子系统模板为 `CreatureSpawn`。主要入口包括 `OnEntityAdded`、`OnEntityRemoved`、`InitializeCreatureTypes`。
- [`SubsystemNames.cs`](SubsystemNames.cs) · 负责世界内的`Names`，子系统模板为 `Names`。主要入口包括 `FindComponentByName`、`FindEntityByName`、`GetEntityName`。
- [`SubsystemPathfinding.cs`](SubsystemPathfinding.cs) · 负责世界内的寻路，子系统模板为 `Pathfinding`。主要入口包括 `Cost`、`Neighbors`、`Heuristic`。
- [`SubsystemSpawn.cs`](SubsystemSpawn.cs) · 负责世界内的生成，子系统模板为 `Spawn`。主要入口包括 `GetSpawnChunk`、`OnEntityAdded`、`OnEntityRemoved`。
