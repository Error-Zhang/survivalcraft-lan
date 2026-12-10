# 玩家状态与方块交互

存放玩家输入、存档数据、统计和起始装备，并处理射线查询和交互分派。

## 文件说明

- [`CharacterSkinsCache.cs`](CharacterSkinsCache.cs) · 缓存已加载的角色皮肤供渲染使用。
- [`InteractionRaycaster.cs`](InteractionRaycaster.cs) · 对玩家交互射线进行查询并识别地形、实体或移动方块目标。
- [`LookControlMode.cs`](LookControlMode.cs) · 选择玩家控制视角旋转的方式。
- [`MinerBlockActions.cs`](MinerBlockActions.cs) · 执行挖掘、放置、瞄准、物品使用和方块交互。
- [`MinerMeleeActions.cs`](MinerMeleeActions.cs) · 处理近战和蓄力铁锤的命中判定、伤害与反馈。
- [`MoveControlMode.cs`](MoveControlMode.cs) · 选择玩家移动的输入方式。
- [`PendingMinerActions.cs`](PendingMinerActions.cs) · 跟踪正在等待动画或回调的玩家挖掘、放置等动作。
- [`PlayerBlockInteraction.cs`](PlayerBlockInteraction.cs) · 按交互优先级把玩家动作分派给命中的方块及其行为。
- [`PlayerClass.cs`](../../../Survivalcraft.Simulation/Players/PlayerClass.cs) · 定义建角时可选的角色类型。
- [`PlayerSpawnMode.cs`](../../../Survivalcraft.Simulation/Players/PlayerSpawnMode.cs) · 定义首次出生、无介绍出生和重生流程。
- [`PlayerData.cs`](PlayerData.cs) · 维护世界内单个玩家的配置、生成状态与当前实体引用。
- [`PlayerInfo.cs`](../../../Survivalcraft.Simulation/Players/PlayerInfo.cs) · 保存界面或联机操作读取的玩家信息。
- [`PlayerInput.cs`](../../../Survivalcraft.Simulation/Players/PlayerInput.cs) · 汇集一帧中的玩家移动、视角和物品操作输入，供客户端和服务端模拟共同使用。
- [`FixedPlayerInputBuffer.cs`](../../../Survivalcraft.Simulation/Players/FixedPlayerInputBuffer.cs) · 将渲染帧输入聚合为固定步长模拟输入，并保留一次性动作边沿。
- [`PlayerItemUsePosition.cs`](PlayerItemUsePosition.cs) · 根据实体朝向、身高、下蹲程度和局部偏移计算使用物品的起点。
- [`PlayerStartLoadouts.cs`](PlayerStartLoadouts.cs) · 加载并为首次生成的玩家应用配置内的服装和物品。
- [`PlayerStats.cs`](../../../Survivalcraft.Simulation/Players/PlayerStats.cs) · 保存单个玩家的游玩统计和生存记录。
- [`PlayerStatsCollection.cs`](../../../Survivalcraft.Simulation/Players/PlayerStatsCollection.cs) · 保存多玩家统计并集中处理统计存档。
- [`RaycastMode.cs`](RaycastMode.cs) · 区分射线用于挖掘、交互或其他类型查询时的匹配规则。
- [`ReplicatedPlayerActions.cs`](ReplicatedPlayerActions.cs) · 消费联机玩家动作，校验服务端挖掘与交互目标，并驱动远端表现。
- [`VrLookControlMode.cs`](VrLookControlMode.cs) · 定义VR `LookControl`可用的模式，包括 `Smooth`、`Snap`。
- [`VrMoveControlMode.cs`](VrMoveControlMode.cs) · 定义VR `MoveControl`可用的模式，包括 `Smooth`、`Teleport`。

## 相关入口

- [目标查询](InteractionRaycaster.cs)
- [方块交互分派](PlayerBlockInteraction.cs)
