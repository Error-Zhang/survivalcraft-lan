# 绘制与预览控件

绘制图形、模型、全景、火焰、进度条和数值条。

## 文件说明

- [`ArrowLineWidget.cs`](ArrowLineWidget.cs) · 实现箭 `Line`控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`ParsePoints`。
- [`BevelledRectangleWidget.cs`](BevelledRectangleWidget.cs) · 实现斜面 `Rectangle`控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`ArrangeOverride`、`QueueBevelledRectangle`。
- [`BusyBarWidget.cs`](BusyBarWidget.cs) · 实现忙碌进度条控件的显示或交互逻辑。主要入口包括 `MeasureOverride`。
- [`ClearWidget.cs`](ClearWidget.cs) · 实现`Clear`控件的显示或交互逻辑。主要入口包括 `MeasureOverride`。
- [`FireWidget.cs`](FireWidget.cs) · 实现火焰控件的显示或交互逻辑。主要入口包括 `MeasureOverride`。
- [`ModelWidget.cs`](ModelWidget.cs) · 实现模型控件的显示或交互逻辑。主要入口包括 `GetAnimationController`、`GetAnimationPlayer`、`AddModel`。
- [`ModelWidgetRenderContext.cs`](ModelWidgetRenderContext.cs) · 实现模型控件绘制 `Context`，提供 `GetMeshTransform`、`GetTextureOverride`、`GetTexture` 等入口。
- [`PanoramaWidget.cs`](PanoramaWidget.cs) · 实现`Panorama`控件的显示或交互逻辑。主要入口包括 `DrawImage`、`DrawSquares`、`MeasureOverride`。
- [`RectangleWidget.cs`](RectangleWidget.cs) · 实现`Rectangle`控件的显示或交互逻辑。主要入口包括 `MeasureOverride`。
- [`ValueBarWidget.cs`](ValueBarWidget.cs) · 实现数值条控件的显示或交互逻辑。主要入口包括 `Flash`、`MeasureOverride`。
