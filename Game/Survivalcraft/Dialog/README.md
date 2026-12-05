# 对话框

包含基础对话框和通用消息、进度、选择及文本输入窗口。专用对话框按场景分组。

## 文件说明

- [`BusyDialog.cs`](BusyDialog.cs) · 显示进度对话框并处理提交、关闭等界面事件。
- [`CancellableBusyDialog.cs`](CancellableBusyDialog.cs) · 显示可取消进度对话框并处理提交、关闭等界面事件。
- [`Dialog.cs`](Dialog.cs) · 提供可显示和关闭的模态对话框基类。
- [`ListSelectionDialog.cs`](ListSelectionDialog.cs) · 显示列表 `Selection`对话框并处理提交、关闭等界面事件。主要入口包括 `Dismiss`。
- [`MessageDialog.cs`](MessageDialog.cs) · 显示消息对话框并处理提交、关闭等界面事件。主要入口包括 `Dismiss`。
- [`MessageDialogButton.cs`](MessageDialogButton.cs) · 定义消息对话框可用的枚举选项，包括 `Button1`、`Button2`。
- [`SureDialog.cs`](SureDialog.cs) · 显示`Sure`对话框并处理提交、关闭等界面事件。
- [`TextBoxDialog.cs`](TextBoxDialog.cs) · 显示文本 `Box`对话框并处理提交、关闭等界面事件。主要入口包括 `Dismiss`。

## 相关入口

- [对话框基类](Dialog.cs)
- [布局资源](../Content/Config/UI/Dialogs/README.md)

## 子目录

- [`BlockEditing/`](BlockEditing/README.md) · 方块编辑对话框
- [`Community/`](Community/README.md) · 社区对话框
- [`Content/`](Content/README.md) · 外部内容对话框
- [`Diagnostics/`](Diagnostics/) · 诊断对话框
- [`InGame/`](InGame/) · 游戏内对话框
- [`Multiplayer/`](Multiplayer/) · 联机对话框
- [`World/`](World/README.md) · 世界设置对话框
