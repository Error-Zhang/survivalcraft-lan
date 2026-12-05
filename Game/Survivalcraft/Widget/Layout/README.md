# 界面布局容器

包含画布、网格、堆叠、可滚动列表、表格和 Flex 等容器。

## 文件说明

- [`CanvasWidget.cs`](CanvasWidget.cs) · 按显式位置排列子控件。
- [`ContainerWidget.cs`](ContainerWidget.cs) · 为拥有子控件的控件提供容器基础实现。
- [`FixedSizePanelWidget.cs`](FixedSizePanelWidget.cs) · 实现固定尺寸面板控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`ArrangeOverride`。
- [`FlexPanelWidget.cs`](FlexPanelWidget.cs) · 按弹性布局规则计算子控件行列、换行和对齐。
- [`GridPanelWidget.cs`](GridPanelWidget.cs) · 以网格坐标安排子控件。
- [`ListPanelWidget.cs`](ListPanelWidget.cs) · 实现列表面板控件的显示或交互逻辑。主要入口包括 `AddItem`、`AddItems`、`RemoveItem`。
- [`ScrollPanelWidget.cs`](ScrollPanelWidget.cs) · 实现`Scroll` 面板控件的显示或交互逻辑。主要入口包括 `StartInitialScroll`、`CalculateScrollAreaLength`、`MeasureOverride`。
- [`StackPanelWidget.cs`](StackPanelWidget.cs) · 实现堆叠面板控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`ArrangeOverride`。
- [`TablePanelWidget.cs`](TablePanelWidget.cs) · 实现表格面板控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`ArrangeOverride`、`SetColSpan`。
- [`UniformSpacingPanelWidget.cs`](UniformSpacingPanelWidget.cs) · 实现等间距面板控件的显示或交互逻辑。主要入口包括 `ArrangeOverride`、`MeasureOverride`。
