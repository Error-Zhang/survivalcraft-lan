# 外部内容提供器

定义外部内容提供器接口，以及本地磁盘、Android 存储、Dropbox 和社区服务等实现。

## 文件说明

- [`AndroidSdCardExternalContentProvider.cs`](../../../Platforms/Android/Game/Content/AndroidSdCardExternalContentProvider.cs) · 提供 Android `SdCard` 外部内容。主要入口包括 `Login`、`Logout`、`List`。
- [`ChineseCommunityExternalContentProvider.cs`](ChineseCommunityExternalContentProvider.cs) · 提供`Chinese` 社区外部内容。主要入口包括 `Login`、`Logout`、`List`。
- [`DiskExternalContentProvider.cs`](DiskExternalContentProvider.cs) · 提供`Disk` 外部内容。主要入口包括 `Download`、`Link`、`List`。
- [`DropboxExternalContentProvider.cs`](DropboxExternalContentProvider.cs) · 提供`Dropbox` 外部内容。主要入口包括 `Succeed`、`Fail`、`Login`。
- [`IExternalContentProvider.cs`](IExternalContentProvider.cs) · 提供`I` 外部内容。
- [`SchubExternalContentProvider.cs`](SchubExternalContentProvider.cs) · 提供`Schub` 外部内容。主要入口包括 `Succeed`、`Fail`、`Login`。

## 相关入口

- [提供器接口](IExternalContentProvider.cs)
