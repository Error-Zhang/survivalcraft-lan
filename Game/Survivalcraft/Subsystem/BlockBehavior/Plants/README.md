# 植被行为

模拟植被生长、落叶、扎根、土壤变化和水生植物状态。

## 文件说明

- [`SubsystemBottomSuckerBlockBehavior.cs`](SubsystemBottomSuckerBlockBehavior.cs) · 处理附底生物的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`OnCollide`、`IsSupport`。
- [`SubsystemCactusBlockBehavior.cs`](SubsystemCactusBlockBehavior.cs) · 处理仙人掌的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`OnPoll`、`OnCollide`。
- [`SubsystemDeciduousLeavesBlockBehavior.cs`](SubsystemDeciduousLeavesBlockBehavior.cs) · 处理落叶树叶的放置、更新或玩家交互等方块事件。主要入口包括 `CreateFallenLeaves`、`OnBlockGenerated`、`OnPoll`。
- [`SubsystemFallenLeavesBlockBehavior.cs`](SubsystemFallenLeavesBlockBehavior.cs) · 处理落叶层的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`OnBlockGenerated`、`OnPoll`。
- [`SubsystemGrassBlockBehavior.cs`](SubsystemGrassBlockBehavior.cs) · 处理草的放置、更新或玩家交互等方块事件。主要入口包括 `OnPoll`、`OnNeighborBlockChanged`、`OnExplosion`。
- [`SubsystemGrassTrapBlockBehavior.cs`](SubsystemGrassTrapBlockBehavior.cs) · 处理草陷阱的放置、更新或玩家交互等方块事件。主要入口包括 `OnCollide`。
- [`SubsystemIvyBlockBehavior.cs`](SubsystemIvyBlockBehavior.cs) · 处理藤蔓的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`OnPoll`。
- [`SubsystemPlantBlockBehavior.cs`](SubsystemPlantBlockBehavior.cs) · 处理植物的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`OnBlockGenerated`、`OnPoll`。
- [`SubsystemSaplingBlockBehavior.cs`](SubsystemSaplingBlockBehavior.cs) · 处理树苗的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`LoadSaplingData`、`SaveSaplingData`。
- [`SubsystemSoilBlockBehavior.cs`](SubsystemSoilBlockBehavior.cs) · 处理土壤的放置、更新或玩家交互等方块事件。主要入口包括 `OnCollide`、`OnPoll`、`OnNeighborBlockChanged`。
- [`SubsystemWaterPlantBlockBehavior.cs`](SubsystemWaterPlantBlockBehavior.cs) · 处理水生植物的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`。
- [`SubsystemWoodBlockBehavior.cs`](SubsystemWoodBlockBehavior.cs) · 处理木质的放置、更新或玩家交互等方块事件。主要入口包括 `OnChunkDiscarding`、`DecayLeavesIfNeeded`。
