# 游戏内控件

包含游戏视口、玩家界面、武器操作、体征和世界列表等控件。

## 文件说明

- [`BowWidget.cs`](BowWidget.cs) · 实现弓控件的显示或交互逻辑。
- [`CrossbowWidget.cs`](CrossbowWidget.cs) · 实现弩控件的显示或交互逻辑。主要入口包括 `SetDraw`、`DrawToPosition`、`PositionToDraw`。
- [`GameWidget.cs`](GameWidget.cs) · 实现游戏控件的显示或交互逻辑。主要入口包括 `FindCamera`、`FindChild`、`AddCamera`。
- [`GamesWidget.cs`](GamesWidget.cs) · 实现`Games`控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`ArrangeOverride`、`Overdraw`。
- [`MusketWidget.cs`](MusketWidget.cs) · 实现火枪控件的显示或交互逻辑。
- [`PlayerModelWidget.cs`](PlayerModelWidget.cs) · 实现玩家模型控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`UpdateCeases`。
- [`PlayerWidget.cs`](PlayerWidget.cs) · 实现玩家控件的显示或交互逻辑。
- [`SubsystemGameWidgets.cs`](SubsystemGameWidgets.cs) · 负责世界内的游戏界面，子系统模板为 `GameWidgets`。主要入口包括 `CalculateSquaredDistanceFromNearestView`、`CalculateDistanceFromNearestView`、`AddGameWidgetForPlayer`。
- [`ViewWidget.cs`](ViewWidget.cs) · 实现`View`控件的显示或交互逻辑。主要入口包括 `ChangeParent`、`MeasureOverride`、`DragDrop`。
- [`VitalStatsWidget.cs`](VitalStatsWidget.cs) · 实现生存体征控件的显示或交互逻辑。
