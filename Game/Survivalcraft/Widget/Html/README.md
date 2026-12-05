# HTML 展示控件

将 HTML 和部分 CSS 样式转换成可测量、排列和绘制的游戏控件。

## 文件说明

- [`CssColorParser.cs`](CssColorParser.cs) · 解析`CssColor`。主要入口包括 `TryParse`。
- [`CssStyleParser.cs`](CssStyleParser.cs) · 解析`CssStyle`。主要入口包括 `ParseDeclarations`、`TryGetBox`、`TryGetDeclaration`。
- [`CssTransformParser.cs`](CssTransformParser.cs) · 解析`CssTransform`。主要入口包括 `TryParseTransform`、`TryParseTransformOrigin`。
- [`HtmlBlockSizerWidget.cs`](HtmlBlockSizerWidget.cs) · 实现HTML 块布局尺寸控件的显示或交互逻辑。主要入口包括 `ResolveAncestorCap`、`MeasureOverride`。
- [`HtmlSpanParser.cs`](HtmlSpanParser.cs) · 解析`HtmlSpan`。主要入口包括 `ParseFragment`、`ParseHtmlNode`、`TryParseCssOpacity`。
- [`HtmlStyleBoxWidget.cs`](HtmlStyleBoxWidget.cs) · 实现`HtmlStyleBox`控件的显示或交互逻辑。主要入口包括 `MeasureOverride`。
- [`HtmlToWidgetsBuilder.cs`](HtmlToWidgetsBuilder.cs) · 构建`HtmlToWidgets`。主要入口包括 `BuildHtml`、`BuildHtmlInto`、`CreateRichText`。
- [`HtmlTransformBoxWidget.cs`](HtmlTransformBoxWidget.cs) · 实现`HtmlTransformBox`控件的显示或交互逻辑。主要入口包括 `ArrangeOverride`。
- [`HtmlWidget.cs`](HtmlWidget.cs) · 实现`Html`控件的显示或交互逻辑。主要入口包括 `MeasureOverride`、`UpdateCeases`、`TryScrollToAnchor`。
