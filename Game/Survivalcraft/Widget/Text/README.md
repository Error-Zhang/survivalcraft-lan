# 文本控件

包含文字标签、消息、链接、字体文本及输入框。

## 文件说明

- [`ClickTextWidget.cs`](ClickTextWidget.cs) · 实现可点击文本控件的显示或交互逻辑。
- [`FontTextWidget.cs`](FontTextWidget.cs) · 实现字体文本控件的显示或交互逻辑。主要入口包括 `QueueGlyphQuad`、`TransformTriangles`、`Flush`。
- [`LabelWidget.cs`](LabelWidget.cs) · 实现标签控件的显示或交互逻辑。
- [`LegacyTextBoxWidget.cs`](LegacyTextBoxWidget.cs) · 实现旧版文本输入控件的显示或交互逻辑。主要入口包括 `MoveNext`、`MeasureOverride`、`EnterText`。
- [`LinkWidget.cs`](LinkWidget.cs) · 实现`Link`控件的显示或交互逻辑。
- [`MessageWidget.cs`](MessageWidget.cs) · 实现消息控件的显示或交互逻辑。主要入口包括 `DisplayMessage`、`AddMessage`、`RemoveMessage`。
- [`TextBoxWidget.cs`](TextBoxWidget.cs) · Survivalcraft Api 所添加的文本框 （支持 Windows IME 输入法, Android IME 适配待开发）。
