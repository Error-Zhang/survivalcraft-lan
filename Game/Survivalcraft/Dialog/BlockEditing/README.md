# 方块编辑对话框

编辑家具、标牌、活塞、存储器、真值表和时延等方块或电路设置。

## 文件说明

- [`BuildFurnitureDialog.cs`](BuildFurnitureDialog.cs) · 显示`Build` 家具对话框并处理提交、关闭等界面事件。主要入口包括 `IsShiftPossible`、`Shift`、`IsDecreaseResolutionPossible`。
- [`EditAdjustableDelayGateDialog.cs`](EditAdjustableDelayGateDialog.cs) · 显示编辑可调延时门对话框并处理提交、关闭等界面事件。主要入口包括 `UpdateControls`、`Dismiss`。
- [`EditMemoryBankDialog.cs`](EditMemoryBankDialog.cs) · 显示编辑存储器对话框并处理提交、关闭等界面事件。主要入口包括 `TextBox_TextChanged`、`Dismiss`。
- [`EditMemoryBankDialogAPI.cs`](EditMemoryBankDialogAPI.cs) · 实现编辑存储器对话框 `API`，提供 `LoadString`、`SaveString`、`initData` 等入口。
- [`EditPistonDialog.cs`](EditPistonDialog.cs) · 显示编辑活塞对话框并处理提交、关闭等界面事件。主要入口包括 `UpdateControls`、`Dismiss`。
- [`EditSignDialog.cs`](EditSignDialog.cs) · 显示编辑标牌对话框并处理提交、关闭等界面事件。主要入口包括 `UpdateControls`、`Dismiss`。
- [`EditTruthTableDialog.cs`](EditTruthTableDialog.cs) · 显示编辑真值表对话框并处理提交、关闭等界面事件。主要入口包括 `Dismiss`。
- [`EditVoltageLevelDialog.cs`](EditVoltageLevelDialog.cs) · 显示编辑电压对话框并处理提交、关闭等界面事件。主要入口包括 `UpdateControls`、`Dismiss`。
