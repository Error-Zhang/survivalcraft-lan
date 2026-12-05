# 通用交互控件

包含按钮、复选框、滑块、评分和树形视图等控件。

## 文件说明

- [`BevelledButtonWidget.cs`](BevelledButtonWidget.cs) · 凸起按钮 Size 须显式设置，未设置时 DesiredSize 恒 (∞,∞)，不参与任何容器的自然尺寸协商。
- [`BitmapButtonWidget.cs`](BitmapButtonWidget.cs) · 实现位图按钮控件的显示或交互逻辑。主要入口包括 `MeasureOverride`。
- [`ButtonWidget.cs`](ButtonWidget.cs) · 实现按钮控件的显示或交互逻辑。
- [`CheckboxWidget.cs`](CheckboxWidget.cs) · 实现`Checkbox`控件的显示或交互逻辑。主要入口包括 `MeasureOverride`。
- [`ClickableWidget.cs`](ClickableWidget.cs) · 实现`Clickable`控件的显示或交互逻辑。主要入口包括 `UpdateCeases`。
- [`SliderWidget.cs`](SliderWidget.cs) · 实现滑块控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`ArrangeOverride`。
- [`StarRatingWidget.cs`](StarRatingWidget.cs) · 实现星级评分控件的显示或交互逻辑。主要入口包括 `MeasureOverride`。
- [`TreeViewWidget.cs`](TreeViewWidget.cs) · 实现树形视图控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`UpdateNodes`、`AddNodeToWidget`。
