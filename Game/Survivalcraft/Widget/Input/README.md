# 输入与拖拽控件

处理设备输入、触屏操作、方向盘、拖拽宿主及目标接口。

## 文件说明

- [`DragHostWidget.cs`](DragHostWidget.cs) · 实现拖拽宿主控件的显示或交互逻辑。主要入口包括 `BeginDrag`、`EndDrag`、`ArrangeOverride`。
- [`IDragTargetWidget.cs`](IDragTargetWidget.cs) · 实现`IDragTarget`控件的显示或交互逻辑。
- [`MoveRoseWidget.cs`](MoveRoseWidget.cs) · 实现移动方向盘控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`GetSubtextureCoords`。
- [`TouchInputWidget.cs`](TouchInputWidget.cs) · 实现触摸输入控件的显示或交互逻辑。
- [`WidgetInput.cs`](WidgetInput.cs) · 实现控件输入，提供 `IsKeyDown`、`IsKeyDownOnce`、`IsKeyDownRepeat` 等入口。
- [`WidgetInputDevice.cs`](WidgetInputDevice.cs) · 定义控件输入 `Device`可用的枚举选项，包括 `None`、`Keyboard`、`MultiKeyboard1`、`MultiKeyboard2`、`MultiKeyboard3`、`MultiKeyboard4`。
