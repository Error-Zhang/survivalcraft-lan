# 富文本绘制与布局

包含分行、样式片段、富内容面板及行内图像加载。

## 文件说明

- [`RichContentBuilder.cs`](RichContentBuilder.cs) · 构建`Rich` 内容。主要入口包括 `HeadingScale`、`CreateRichText`、`CreatePanel`。
- [`RichContentImageLoader.cs`](RichContentImageLoader.cs) · 加载`Rich` 内容图像。主要入口包括 `IsFrameExplicit`、`IsFrameApplied`、`RefitFrame`。
- [`RichContentPalette.cs`](RichContentPalette.cs) · 定义`Rich` 内容调色板。
- [`RichContentPanel.cs`](RichContentPanel.cs) · 实现`Rich` 内容面板，提供 `MeasureOverride` 等入口。
- [`RichTextLayout.cs`](RichTextLayout.cs) · 实现`Rich` 文本布局，提供 `CalculateLineHeight`、`Layout`、`MeasureRunWidth` 等入口。
- [`RichTextWidget.cs`](RichTextWidget.cs) · 实现`Rich` 文本控件的显示或交互逻辑。主要入口包括 `MarkLayoutDirty`、`MeasureOverride`、`CalculateLineHeight`。
- [`SpanBorder.cs`](SpanBorder.cs) · 定义`SpanBorder`。
- [`TextLine.cs`](TextLine.cs) · 定义文本 `Line`。包含 `TextRun`、`TextLine`。
- [`TextSpan.cs`](TextSpan.cs) · 定义文本 `Span`。
