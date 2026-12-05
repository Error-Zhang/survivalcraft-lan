# 世界设置对话框

用于选择模式、编辑种子与调色板，并向玩家显示出生或季节提示。

## 文件说明

- [`EditColorDialog.cs`](EditColorDialog.cs) · 显示编辑颜色对话框并处理提交、关闭等界面事件。主要入口包括 `UpdateControls`、`GetColorString`、`Dismiss`。
- [`EditPaletteDialog.cs`](EditPaletteDialog.cs) · 显示编辑调色板对话框并处理提交、关闭等界面事件。主要入口包括 `Dismiss`。
- [`EditWorldSeedDialog.cs`](EditWorldSeedDialog.cs) · 显示编辑世界种子对话框并处理提交、关闭等界面事件。主要入口包括 `SeedToTrueSeed`。
- [`SelectGameModeDialog.cs`](SelectGameModeDialog.cs) · 显示选择世界模式对话框并处理提交、关闭等界面事件。主要入口包括 `GetAllowedGameModes`。
- [`SpawnDialog.cs`](SpawnDialog.cs) · 显示生成对话框并处理提交、关闭等界面事件。
- [`UnSeasonSpawnDialog.cs`](UnSeasonSpawnDialog.cs) · 显示`Un` 季节生成对话框并处理提交、关闭等界面事件。
