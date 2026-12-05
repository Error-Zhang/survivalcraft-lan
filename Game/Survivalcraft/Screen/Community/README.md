# 社区页面

实现社区主页面、帖子、推荐、用户发布与设置界面，以及展示用格式化和图片加载。

## 文件说明

- [`Community.Auth.cs`](Community.Auth.cs) · 包含 `Community` 的认证功能实现。
- [`Community.Featured.cs`](Community.Featured.cs) · 包含 `Community` 的推荐内容功能实现。
- [`Community.Posts.cs`](Community.Posts.cs) · 包含 `Community` 的`Posts`功能实现。主要入口包括 `FindMatchingPostVersion`。
- [`Community.Ui.cs`](Community.Ui.cs) · 包含 `Community` 的`Ui`功能实现。主要入口包括 `GetVersionFilterName`、`OnLoginStateChanged`。
- [`CommunityMyPublishedScreen.cs`](CommunityMyPublishedScreen.cs) · 我的发布屏（终端屏），本账号发布的资源列表。
- [`CommunityScreen.cs`](CommunityScreen.cs) · 构建社区页面并处理界面事件。主要入口包括 `Enter`、`Leave`。
- [`CommunityScreenBase.cs`](CommunityScreenBase.cs) · 四屏（社区/本地/我的发布/More）公共样板，ctor 订阅静态事件，Dispose（换语言整表重建的唯一生命周期终点）确定性退订。
- [`CommunitySettingsScreen.cs`](CommunitySettingsScreen.cs) · 构建社区设置页面并处理界面事件。主要入口包括 `Enter`、`Leave`、`SetSharedStatus`。
- [`CommunityTimeFormatter.cs`](CommunityTimeFormatter.cs) · 格式化社区时间。主要入口包括 `FormatTime`、`FormatDate`。
- [`CommunityVersionCompatibilityFormatter.cs`](CommunityVersionCompatibilityFormatter.cs) · 格式化社区版本兼容性。主要入口包括 `GetVersionCompatibilityInfo`、`IsCurrentVersion`。
- [`CommunityVersionDetailFormatter.cs`](CommunityVersionDetailFormatter.cs) · 帖子版本详情内容提取与版本文本格式化，Content/ExtensionData 里的服务端内容 原样透传给详情弹窗 content 区（弹窗与列表渲染复用其 helper）。
- [`EvictableTextureCache.cs`](EvictableTextureCache.cs) · 有容量上限的纹理缓存。
- [`HtmlTextUtils.cs`](HtmlTextUtils.cs) · 实现`Html` 文本 `Utils`，提供 `HasVisibleText`、`GetListMarker`、`FormatLetterSequence` 等入口。
- [`ModpackIconLoader.cs`](ModpackIconLoader.cs) · 加载整合包 `Icon`。主要入口包括 `TryGetCachedTexture`、`IsMissing`、`MarkMissing`。
- [`ModpackIconManager.cs`](ModpackIconManager.cs) · 整合包图标加载协调器，持有"等待加载完成"的图标 widget 名册与已装/缺失判定，屏侧只转发。
- [`PostDetailsHeaderBuilder.cs`](PostDetailsHeaderBuilder.cs) · 详情弹窗 header 区构建器，本地结构化数据直接产 widget（不经 HTML 拼接再解析）， 不进入自动翻译载荷。
- [`PostIconLoader.cs`](PostIconLoader.cs) · 帖子树图标进程级加载器，共享缓存/在途请求去重/异步下载解码。

## 子目录

- [`Models/`](Models/) · 社区页面模型
