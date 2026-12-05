# 原版社区界面

包含原版社区页面、内容条目和对应的网络数据管理。

## 文件说明

- [`OldCommunityContentScreen.cs`](OldCommunityContentScreen.cs) · 构建`Old` 社区内容页面并处理界面事件。主要入口包括 `Enter`、`PopulateList`、`DownloadEntry`。
- [`OriginalCommunityContentEntry.cs`](OriginalCommunityContentEntry.cs) · 表示`Original` 社区内容条目。
- [`OriginalCommunityContentManager.cs`](OriginalCommunityContentManager.cs) · 管理`Original` 社区内容。主要入口包括 `GetDownloadedContentAddress`、`IsContentRated`、`List`。
- [`OriginalCommunityContentScreen.cs`](OriginalCommunityContentScreen.cs) · 构建`Original` 社区内容页面并处理界面事件。主要入口包括 `Enter`、`PopulateList`、`DownloadEntry`。
- [`OriginalExternalContentType.cs`](OriginalExternalContentType.cs) · 定义`Original` 外部内容可用的枚举选项，包括 `Unknown`、`Directory`、`World`、`BlocksTexture`、`CharacterSkin`、`FurniturePack`。
