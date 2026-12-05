# 玩家组件

包含玩家输入、HUD、挖掘与交互、进食、体征及铁锤攻击组件。

## 文件说明

- [`ComponentAimingSights.cs`](ComponentAimingSights.cs) · 提供瞄准辅助组件，挂载模板为 `AimingSights`。主要入口包括 `ShowAimingSights`。
- [`ComponentAutoJump.cs`](ComponentAutoJump.cs) · 提供自动跳跃组件，挂载模板为 `AutoJump`。
- [`ComponentBlockHighlight.cs`](ComponentBlockHighlight.cs) · 提供方块高亮组件，挂载模板为 `BlockHighlight`。主要入口包括 `DrawRayHighlight`、`DrawReticleHighlight`、`DrawFillHighlight`。
- [`ComponentDiggingCracks.cs`](ComponentDiggingCracks.cs) · 提供挖掘裂纹组件，挂载模板为 `DiggingCracks`。主要入口包括 `Geometry`。
- [`ComponentGui.cs`](ComponentGui.cs) · 提供游戏界面组件，挂载模板为 `Gui`。主要入口包括 `DisplayLargeMessage`、`DisplaySmallMessage`、`IsGameMenuDialogVisible`。
- [`ComponentInput.cs`](ComponentInput.cs) · 提供输入组件，挂载模板为 `Input`。主要入口包括 `SetSplitSourceInventoryAndSlot`、`CalculateVrHandRay`、`UpdateSprintGesture`。
- [`ComponentLevel.cs`](ComponentLevel.cs) · 提供等级组件，挂载模板为 `Level`。主要入口包括 `AddExperience`、`GenerateStrengthFactors`、`GenerateResilienceFactors`。
- [`ComponentMiner.cs`](ComponentMiner.cs) · 执行射线目标查询、挖掘、放置、工具使用和近战等玩家动作。
- [`ComponentPickableGathererPlayer.cs`](ComponentPickableGathererPlayer.cs) · 提供掉落物拾取玩家组件，挂载模板为 `PickableGathererPlayer`。主要入口包括 `CanGatherPickable`、`GatherPickable`。
- [`ComponentPlayer.cs`](ComponentPlayer.cs) · 关联玩家数据和实体组件，推进该玩家的游戏内状态。
- [`ComponentPlayerEating.cs`](ComponentPlayerEating.cs) · 推进玩家进食动作并把结果应用到物品和体征。
- [`ComponentPlayerHammerAttack.cs`](ComponentPlayerHammerAttack.cs) · 处理玩家的铁锤蓄力和释放攻击。
- [`ComponentScreenOverlays.cs`](ComponentScreenOverlays.cs) · 提供屏幕覆盖效果组件，挂载模板为 `ScreenOverlays`。主要入口包括 `DrawOverlay`、`DrawTexturedOverlay`、`DrawIceOverlay`。
- [`ComponentSleep.cs`](ComponentSleep.cs) · 提供睡眠组件，挂载模板为 `Sleep`。主要入口包括 `CanSleep`、`Sleep`、`WakeUp`。
- [`ComponentVitalStats.cs`](ComponentVitalStats.cs) · 提供生存体征组件，挂载模板为 `VitalStats`。主要入口包括 `EatWithoutSound`、`Eat`、`MakeSleepy`。

## 相关入口

- [玩家组件](ComponentPlayer.cs)
- [挖掘与交互](ComponentMiner.cs)
