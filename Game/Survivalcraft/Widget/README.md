# 界面控件

存放控件基类、尺寸与对齐规则、布局容器和按场景使用的控件。

## 文件说明

- [`Widget.cs`](Widget.cs) · 实现控件树的公共测量、布局、输入和绘制流程。
- [`WidgetAlignment.cs`](WidgetAlignment.cs) · 定义控件 `Alignment`可用的枚举选项，包括 `Near`、`Center`、`Far`、`Stretch`。
- [`WidgetsList.cs`](WidgetsList.cs) · 管理控件集合及对其中控件的查找与遍历。

## 相关入口

- [控件基类](Widget.cs)
- [控件模板](../Content/Config/UI/Widgets/README.md)

## 子目录

- [`Community/`](Community/README.md) · 社区控件
- [`Controls/`](Controls/README.md) · 通用交互控件
- [`Furniture/`](Furniture/) · 家具控件
- [`Game/`](Game/README.md) · 游戏内控件
- [`Graphics/`](Graphics/README.md) · 绘制与预览控件
- [`Html/`](Html/README.md) · HTML 展示控件
- [`Input/`](Input/README.md) · 输入与拖拽控件
- [`Inventory/`](Inventory/README.md) · 物品栏与合成控件
- [`Layout/`](Layout/README.md) · 界面布局容器
- [`Markdown/`](Markdown/) · Markdown 展示控件
- [`Mods/`](Mods/) · 模组控件
- [`RichText/`](RichText/README.md) · 富文本绘制与布局
- [`Text/`](Text/README.md) · 文本控件
