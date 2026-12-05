# 建筑方块行为

处理门、栅栏、楼梯、告示牌、家具等建筑方块的交互和状态更新。

## 文件说明

- [`SubsystemCarpetBlockBehavior.cs`](SubsystemCarpetBlockBehavior.cs) · 处理地毯的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`OnPoll`。
- [`SubsystemDoorBlockBehavior.cs`](SubsystemDoorBlockBehavior.cs) · 处理门的放置、支撑校验、开启和关闭。
- [`SubsystemFenceBlockBehavior.cs`](SubsystemFenceBlockBehavior.cs) · 处理栅栏的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`UpdateVariant`。
- [`SubsystemFenceGateBlockBehavior.cs`](SubsystemFenceGateBlockBehavior.cs) · 处理栅栏门的放置、更新或玩家交互等方块事件。主要入口包括 `OpenCloseGate`、`IsGateElectricallyConnected`、`OnInteract`。
- [`SubsystemFurnitureBlockBehavior.cs`](SubsystemFurnitureBlockBehavior.cs) · 处理家具的放置、更新或玩家交互等方块事件。主要入口包括 `GetDesign`、`FindMatchingDesign`、`FindMatchingDesignChain`。
- [`SubsystemGravestoneBlockBehavior.cs`](SubsystemGravestoneBlockBehavior.cs) · 处理墓碑的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`。
- [`SubsystemLadderBlockBehavior.cs`](SubsystemLadderBlockBehavior.cs) · 处理梯子的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`。
- [`SubsystemSignBlockBehavior.cs`](SubsystemSignBlockBehavior.cs) · 处理标牌的放置、更新或玩家交互等方块事件。主要入口包括 `GetSignData`、`SetSignData`、`OnNeighborBlockChanged`。
- [`SubsystemStairsBlockBehavior.cs`](SubsystemStairsBlockBehavior.cs) · 处理楼梯的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`OnBlockGenerated`、`UpdateIsCorner`。
- [`SubsystemTrapdoorBlockBehavior.cs`](SubsystemTrapdoorBlockBehavior.cs) · 处理活板门的放置、更新或玩家交互等方块事件。主要入口包括 `IsTrapdoorElectricallyConnected`、`OpenCloseTrapdoor`、`OnInteract`。
