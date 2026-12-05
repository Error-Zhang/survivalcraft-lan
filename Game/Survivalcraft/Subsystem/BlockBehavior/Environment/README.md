# 环境方块行为

模拟火、液体、积雪、坍塌等地形变化，并更新火把和营火等方块。

## 文件说明

- [`SubsystemBedrockBlockBehavior.cs`](SubsystemBedrockBlockBehavior.cs) · 处理基岩的放置、更新或玩家交互等方块事件。主要入口包括 `OnInteract`。
- [`SubsystemCampfireBlockBehavior.cs`](SubsystemCampfireBlockBehavior.cs) · 处理营火的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`OnBlockModified`、`OnBlockGenerated`。
- [`SubsystemCollapsingBlockBehavior.cs`](SubsystemCollapsingBlockBehavior.cs) · 处理坍塌方块的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`MovingBlocksCollidedWithTerrain`、`MovingBlocksStopped`。
- [`SubsystemFireBlockBehavior.cs`](SubsystemFireBlockBehavior.cs) · 处理火焰的放置、更新或玩家交互等方块事件。主要入口包括 `IsCellOnFire`、`SetCellOnFire`、`OnNeighborBlockChanged`。
- [`SubsystemFluidBlockBehavior.cs`](SubsystemFluidBlockBehavior.cs) · 处理流体的放置、更新或玩家交互等方块事件。主要入口包括 `UpdateIsTop`、`OnBlockModified`、`OnNeighborBlockChanged`。
- [`SubsystemInWaterBlockBehavior.cs`](SubsystemInWaterBlockBehavior.cs) · 处理水中放置的物品的放置、更新或玩家交互等方块事件。主要入口包括 `OnItemHarvested`。
- [`SubsystemMagmaBlockBehavior.cs`](SubsystemMagmaBlockBehavior.cs) · 处理岩浆的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`OnFluidInteract`、`ApplyMagmaNeighborhoodEffect`。
- [`SubsystemSnowBlockBehavior.cs`](SubsystemSnowBlockBehavior.cs) · 处理雪的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`CanSupportSnow`、`CanBeReplacedBySnow`。
- [`SubsystemTorchBlockBehavior.cs`](SubsystemTorchBlockBehavior.cs) · 处理火把的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`OnBlockModified`、`OnBlockGenerated`。
- [`SubsystemWaterBlockBehavior.cs`](SubsystemWaterBlockBehavior.cs) · 处理水的放置、更新或玩家交互等方块事件。主要入口包括 `OnFluidInteract`、`OnItemHarvested`。
