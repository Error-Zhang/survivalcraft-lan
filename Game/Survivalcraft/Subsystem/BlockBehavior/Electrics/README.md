# 电路方块行为

处理电路元件的挂载、编辑及活塞等设备与地形的交互。

## 文件说明

- [`SubsystemAdjustableDelayGateBlockBehavior.cs`](SubsystemAdjustableDelayGateBlockBehavior.cs) · 处理可调延时门的放置、更新或玩家交互等方块事件。主要入口包括 `OnEditInventoryItem`、`OnEditBlock`。
- [`SubsystemBatteryBlockBehavior.cs`](SubsystemBatteryBlockBehavior.cs) · 处理电池的放置、更新或玩家交互等方块事件。主要入口包括 `OnEditInventoryItem`、`OnEditBlock`。
- [`SubsystemButtonBlockBehavior.cs`](SubsystemButtonBlockBehavior.cs) · 处理按钮的放置、更新或玩家交互等方块事件。主要入口包括 `OnEditInventoryItem`、`OnEditBlock`。
- [`SubsystemElectricBlockBehavior.cs`](SubsystemElectricBlockBehavior.cs) · 处理`Electric`的放置、更新或玩家交互等方块事件。主要入口包括 `OnBlockGenerated`、`OnBlockModified`、`OnBlockStartMoving`。
- [`SubsystemMemoryBankBlockBehavior.cs`](SubsystemMemoryBankBlockBehavior.cs) · 处理存储器的放置、更新或玩家交互等方块事件。主要入口包括 `OnEditInventoryItem`、`OnEditBlock`。
- [`SubsystemMetersBlockBehavior.cs`](SubsystemMetersBlockBehavior.cs) · 处理`Meters`的放置、更新或玩家交互等方块事件。主要入口包括 `OnNeighborBlockChanged`、`OnBlockModified`、`OnBlockGenerated`。
- [`SubsystemPistonBlockBehavior.cs`](SubsystemPistonBlockBehavior.cs) · 处理活塞的放置、更新或玩家交互等方块事件。主要入口包括 `AdjustPiston`、`OnEditInventoryItem`、`OnEditBlock`。
- [`SubsystemSwitchBlockBehavior.cs`](SubsystemSwitchBlockBehavior.cs) · 处理开关的放置、更新或玩家交互等方块事件。主要入口包括 `OnEditInventoryItem`、`OnEditBlock`。
- [`SubsystemTruthTableCircuitBlockBehavior.cs`](SubsystemTruthTableCircuitBlockBehavior.cs) · 处理真值表电路的放置、更新或玩家交互等方块事件。主要入口包括 `OnEditInventoryItem`、`OnEditBlock`。
