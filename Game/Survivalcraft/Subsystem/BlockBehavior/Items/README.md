# 通用物品行为

实现桶、蛋、肥料、烟花、工具等物品的使用或更新行为。

## 文件说明

- [`SubsystemBucketBlockBehavior.cs`](SubsystemBucketBlockBehavior.cs) · 处理桶的放置、更新或玩家交互等方块事件。主要入口包括 `OnUse`。
- [`SubsystemEggBlockBehavior.cs`](SubsystemEggBlockBehavior.cs) · 处理蛋的放置、更新或玩家交互等方块事件。主要入口包括 `OnHitAsProjectile`。
- [`SubsystemExperienceBlockBehavior.cs`](SubsystemExperienceBlockBehavior.cs) · 处理经验的放置、更新或玩家交互等方块事件。主要入口包括 `OnPickableGathered`。
- [`SubsystemFertilizerBlockBehavior.cs`](SubsystemFertilizerBlockBehavior.cs) · 处理肥料的放置、更新或玩家交互等方块事件。主要入口包括 `OnUse`。
- [`SubsystemFireworksBlockBehavior.cs`](SubsystemFireworksBlockBehavior.cs) · 处理烟花的放置、更新或玩家交互等方块事件。主要入口包括 `ExplodeFireworks`、`OnFiredAsProjectile`、`OnHitAsProjectile`。
- [`SubsystemHammerBlockBehavior.cs`](SubsystemHammerBlockBehavior.cs) · 处理铁锤的放置、更新或玩家交互等方块事件。主要入口包括 `CanUse`、`OnUse`。
- [`SubsystemMagnetBlockBehavior.cs`](SubsystemMagnetBlockBehavior.cs) · 处理磁铁的放置、更新或玩家交互等方块事件。主要入口包括 `FindNearestCompassTarget`、`OnNeighborBlockChanged`。
- [`SubsystemMatchBlockBehavior.cs`](SubsystemMatchBlockBehavior.cs) · 处理火柴的放置、更新或玩家交互等方块事件。主要入口包括 `OnUse`。
- [`SubsystemRakeBlockBehavior.cs`](SubsystemRakeBlockBehavior.cs) · 处理耙的放置、更新或玩家交互等方块事件。主要入口包括 `OnUse`。
- [`SubsystemRotBlockBehavior.cs`](SubsystemRotBlockBehavior.cs) · 处理腐烂物品的放置、更新或玩家交互等方块事件。主要入口包括 `OnPoll`、`ItemsScanned`。
- [`SubsystemSpikesBlockBehavior.cs`](SubsystemSpikesBlockBehavior.cs) · 处理尖刺的放置、更新或玩家交互等方块事件。主要入口包括 `RetractExtendSpikes`、`OnCollide`、`OnEntityRemoved`。
- [`SubsystemTreasureGeneratorBlockBehavior.cs`](SubsystemTreasureGeneratorBlockBehavior.cs) · 处理宝藏生成器的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`。
