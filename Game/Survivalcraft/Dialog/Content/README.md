# 外部内容对话框

处理外部内容类型与来源的选择、链接下载，以及模组和整合包详情。

## 文件说明

- [`DownloadContentFromLinkDialog.cs`](DownloadContentFromLinkDialog.cs) · 显示下载内容 `FromLink`对话框并处理提交、关闭等界面事件。
- [`ExternalContentLinkDialog.cs`](ExternalContentLinkDialog.cs) · 显示外部内容 `Link`对话框并处理提交、关闭等界面事件。
- [`LoginDialog.cs`](LoginDialog.cs) · 显示登录对话框并处理提交、关闭等界面事件。主要入口包括 `makeTextBox`、`makeButton`。
- [`ModDetailsDialog.cs`](ModDetailsDialog.cs) · 显示模组详情对话框并处理提交、关闭等界面事件。主要入口包括 `UpdateTitleAndTriggerEnableButton`。
- [`ModpackDetailsDialog.cs`](ModpackDetailsDialog.cs) · 整合包详情对话框，字段行 + 条目清单 + 五按钮（启停/补装/删除/上传/关闭）。
- [`SelectExternalContentProviderDialog.cs`](SelectExternalContentProviderDialog.cs) · 显示选择外部内容提供器对话框并处理提交、关闭等界面事件。
- [`SelectExternalContentTypeDialog.cs`](SelectExternalContentTypeDialog.cs) · 显示选择外部内容 `Type`对话框并处理提交、关闭等界面事件。
