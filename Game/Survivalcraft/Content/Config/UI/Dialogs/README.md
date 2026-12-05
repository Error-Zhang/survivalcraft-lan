# 对话框布局

存放对话框的 XML 控件树和显示参数。对应的界面逻辑位于共享项目的 `Dialog/`。

## 文件说明

- [`BuildFurnitureDialog.xml`](BuildFurnitureDialog.xml) · 定义`Build` 家具对话框的 XML 布局，包括 `BuildFurnitureDialog.Name`、`BuildFurnitureDialog.Status` 等控件。
- [`BusyDialog.xml`](BusyDialog.xml) · 定义进度对话框的 XML 布局，包括 `BusyDialog.LargeLabel`、`BusyDialog.SmallLabel` 等控件。
- [`CancellableBusyDialog.xml`](CancellableBusyDialog.xml) · 定义可取消进度对话框的 XML 布局，包括 `CancellableBusyDialog.LargeLabel`、`CancellableBusyDialog.SmallLabel` 等控件。
- [`CommunityDownloadDialog.xml`](CommunityDownloadDialog.xml) · 定义社区下载对话框的 XML 布局，包括 `DownloadDialog.Title`、`DownloadDialog.Status` 等控件。
- [`CommunityDownloadFailureDialog.xml`](CommunityDownloadFailureDialog.xml) · 定义社区下载 `Failure`对话框的 XML 布局，包括 `DownloadFailureDialog.Title`、`DownloadFailureDialog.CopyLinkButton` 等控件。
- [`CommunityDownloadQueueDialog.xml`](CommunityDownloadQueueDialog.xml) · 定义社区下载队列对话框的 XML 布局，包括 `DownloadQueueDialog.TaskList`、`DownloadQueueDialog.Selection` 等控件。
- [`CommunityFiltersDialog.xml`](CommunityFiltersDialog.xml) · 定义社区 `Filters`对话框的 XML 布局，包括 `FiltersDialog.FileTypeButton`、`FiltersDialog.IgnoreFileType` 等控件。
- [`CommunityImportOverwriteDialog.xml`](CommunityImportOverwriteDialog.xml) · 定义社区导入覆盖对话框的 XML 布局，包括 `ImportOverwriteDialog.Message`、`ImportOverwriteDialog.OverwriteButton` 等控件。
- [`CommunityLoginDialog.xml`](CommunityLoginDialog.xml) · 定义社区登录对话框的 XML 布局，包括 `LoginDialog.AccountBox`、`LoginDialog.PasswordBox` 等控件。
- [`CommunityMissingDependenciesDialog.xml`](CommunityMissingDependenciesDialog.xml) · 定义社区缺失 `Dependencies`对话框的 XML 布局，包括 `MissingDependenciesDialog.TitleLabel`、`MissingDependenciesDialog.ModNameLabel` 等控件。
- [`CommunityModReviewDialog.xml`](CommunityModReviewDialog.xml) · 定义社区模组评价对话框的 XML 布局，包括 `ModReviewDialog.Title`、`ModReviewDialog.ModNameLabel` 等控件。
- [`CommunityModVersionsDialog.xml`](CommunityModVersionsDialog.xml) · 定义社区模组 `Versions`对话框的 XML 布局，包括 `ModVersionsDialog.PostTitleLabel`、`ModVersionsDialog.ListPanel` 等控件。
- [`CommunityModpackFileConflictDialog.xml`](CommunityModpackFileConflictDialog.xml) · 定义社区整合包文件冲突对话框的 XML 布局，包括 `ModpackFileConflictDialog.Message`、`ModpackFileConflictDialog.OverwriteButton` 等控件。
- [`CommunityPostDetailsDialog.xml`](CommunityPostDetailsDialog.xml) · 定义社区帖子 `Details`对话框的 XML 布局，包括 `PostDetailsDialog.Title`、`PostDetailsDialog.ScrollPanel` 等控件。
- [`ConnectServerDialog.xml`](ConnectServerDialog.xml) · 定义连接服务器对话框的 XML 布局，包括 `ConnectServerDialog.Title`、`ConnectServerDialog.IpLabel` 等控件。
- [`DownloadContentFromLinkDialog.xml`](DownloadContentFromLinkDialog.xml) · 定义下载内容 `FromLink`对话框的 XML 布局，包括 `DownloadContentFromLinkDialog.UrlBox`、`DownloadContentFromLinkDialog.ConfirmButton` 等控件。
- [`EditAdjustableDelayGateDialog.xml`](EditAdjustableDelayGateDialog.xml) · 定义编辑可调延时门对话框的 XML 布局，包括 `EditAdjustableDelayGateDialog.MinusButton`、`EditAdjustableDelayGateDialog.Label` 等控件。
- [`EditCommunityServerInfoDialog.xml`](EditCommunityServerInfoDialog.xml) · 定义编辑社区服务器对话框的 XML 布局，包括 `EditCommunityServerInfoDialog.OriginalCheckbox`、`EditCommunityServerInfoDialog.ChineseCheckbox` 等控件。
- [`EditDownloadSourceInfoDialog.xml`](EditDownloadSourceInfoDialog.xml) · 定义`Edit` 下载来源信息对话框的 XML 布局，包括 `EditDownloadSourceInfoDialog.Name`、`EditDownloadSourceInfoDialog.Host` 等控件。
- [`EditMemoryBankDialog.xml`](EditMemoryBankDialog.xml) · 定义编辑存储器对话框的 XML 布局，包括 `EditMemoryBankDialog.GridPanel`、`EditMemoryBankDialog.Line0` 等控件。
- [`EditPaletteDialog.xml`](EditPaletteDialog.xml) · 定义编辑调色板对话框的 XML 布局，包括 `EditPaletteDialog.ListPanel`、`EditPaletteDialog.OK` 等控件。
- [`EditPistonDialog.xml`](EditPistonDialog.xml) · 定义编辑活塞对话框的 XML 布局，包括 `EditPistonDialog.Title`、`EditPistonDialog.Label1` 等控件。
- [`EditSignDialog.xml`](EditSignDialog.xml) · 定义编辑标牌对话框的 XML 布局，包括 `EditSignDialog.LinesPage`、`EditSignDialog.TextBox1` 等控件。
- [`EditTruthTableDialog.xml`](EditTruthTableDialog.xml) · 定义编辑真值表对话框的 XML 布局，包括 `EditTruthTableDialog.GridPanel`、`EditTruthTableDialog.Line0` 等控件。
- [`EditVoltageLevelDialog.xml`](EditVoltageLevelDialog.xml) · 定义编辑电压对话框的 XML 布局，包括 `EditVoltageLevelDialog.VoltageSlider`、`EditVoltageLevelDialog.OK` 等控件。
- [`EditWorldSeedDialog.xml`](EditWorldSeedDialog.xml) · 定义编辑世界种子对话框的 XML 布局，包括 `EditWorldSeedDialog.WorldSeedTextBox`、`EditWorldSeedDialog.WorldSeedLabel` 等控件。
- [`ExternalContentLinkDialog.xml`](ExternalContentLinkDialog.xml) · 定义外部内容 `Link`对话框的 XML 布局，包括 `ExternalContentLinkDialog.TextBox`、`ExternalContentLinkDialog.OkButton` 等控件。
- [`GameMenuDialog.xml`](GameMenuDialog.xml) · 定义游戏 `Menu`对话框的 XML 布局，包括 `StatsPanel`、`Resume` 等控件。
- [`GamepadHelpDialog.xml`](GamepadHelpDialog.xml) · 定义手柄帮助对话框的 XML 布局。
- [`KeyboardHelpDialog.xml`](KeyboardHelpDialog.xml) · 定义键盘帮助对话框的 XML 布局。
- [`LanRoomDialog.xml`](LanRoomDialog.xml) · 定义局域网 `Room`对话框的 XML 布局，包括 `RoomStatus`、`ToggleLan` 等控件。
- [`LevelFactorDialog.xml`](LevelFactorDialog.xml) · 定义等级加成对话框的 XML 布局，包括 `LevelFactorDialog.Title`、`LevelFactorDialog.Description` 等控件。
- [`ListSelectionDialog.xml`](ListSelectionDialog.xml) · 定义列表 `Selection`对话框的 XML 布局，包括 `ListSelectionDialog.Title`、`ListSelectionDialog.Content` 等控件。
- [`MessageDialog.xml`](MessageDialog.xml) · 定义消息对话框的 XML 布局，包括 `MessageDialog.LargeLabel`、`MessageDialog.SmallLabel` 等控件。
- [`ModDetailsDialog.xml`](ModDetailsDialog.xml) · 定义模组详情对话框的 XML 布局，包括 `ModDetailsDialog.Title`、`ModDetailsDialog.Content` 等控件。
- [`ModpackDetailsDialog.xml`](ModpackDetailsDialog.xml) · 定义整合包 `Details`对话框的 XML 布局，包括 `ModpackDetailsDialog.Title`、`ModpackDetailsDialog.Content` 等控件。
- [`MoreCommunityLinkDialog.xml`](MoreCommunityLinkDialog.xml) · 定义`More` 社区 `Link`对话框的 XML 布局，包括 `MoreCommunityLinkDialog.User`、`MoreCommunityLinkDialog.ChangeUser` 等控件。
- [`PlayWithFriendsDialog.xml`](PlayWithFriendsDialog.xml) · 定义好友联机对话框的 XML 布局，包括 `PlayWithFriendsDialog.Title`、`PlayWithFriendsDialog.Message` 等控件。
- [`PublishCommunityLinkDialog.xml`](PublishCommunityLinkDialog.xml) · 定义发布社区 `Link`对话框的 XML 布局，包括 `PublishCommunityLinkDialog.Link`、`PublishCommunityLinkDialog.Name` 等控件。
- [`RateCommunityContentDialog.xml`](RateCommunityContentDialog.xml) · 定义`Rate` 社区内容对话框的 XML 布局，包括 `RateCommunityContentDialog.Name`、`RateCommunityContentDialog.StarRating` 等控件。
- [`RemoteControlDialog.xml`](RemoteControlDialog.xml) · 定义`RemoteControl`对话框的 XML 布局，包括 `RemoteControlDialog.StatusLabel`、`RemoteControlDialog.StatusButton` 等控件。
- [`ReportCommunityContentDialog.xml`](ReportCommunityContentDialog.xml) · 定义举报社区内容对话框的 XML 布局，包括 `ReportCommunityContentDialog.Name`、`ReportCommunityContentDialog.Container` 等控件。
- [`RestartConfirmDialog.xml`](RestartConfirmDialog.xml) · 定义重启确认对话框的 XML 布局，包括 `RestartConfirmDialog.Title`、`RestartConfirmDialog.Message` 等控件。
- [`RunJsDialog.xml`](RunJsDialog.xml) · 定义运行 JavaScript对话框的 XML 布局，包括 `RunJsDialog.Input`、`RunJsDialog.Output` 等控件。
- [`SelectClassSubstituteDialog.xml`](SelectClassSubstituteDialog.xml) · 定义选择 `ClassSubstitute`对话框的 XML 布局，包括 `SelectClassSubstituteDialog.ListPanel`、`SelectClassSubstituteDialog.Description` 等控件。
- [`SelectCommunityServerDialog.xml`](SelectCommunityServerDialog.xml) · 定义选择社区服务器对话框的 XML 布局，包括 `SelectCommunityServerDialog.ListPanel`、`SelectCommunityServerDialog.Open` 等控件。
- [`SelectDownloadSourceDialog.xml`](SelectDownloadSourceDialog.xml) · 定义选择下载来源对话框的 XML 布局，包括 `SelectDownloadSourceDialog.ListPanel`、`SelectDownloadSourceDialog.SetDefault` 等控件。
- [`SpawnDialog.xml`](SpawnDialog.xml) · 定义生成对话框的 XML 布局，包括 `SpawnDialog.SeasonLabel`、`SpawnDialog.LargeLabel` 等控件。
- [`TextBoxDialog.xml`](TextBoxDialog.xml) · 定义文本 `Box`对话框的 XML 布局，包括 `TextBoxDialog.Title`、`TextBoxDialog.TextBox` 等控件。
- [`UnSeasonSpawnDialog.xml`](UnSeasonSpawnDialog.xml) · 定义`Un` 季节生成对话框的 XML 布局，包括 `UnSeasonSpawnDialog.LargeLabel`、`UnSeasonSpawnDialog.Progress` 等控件。
- [`ViewGameLogDialog.xml`](ViewGameLogDialog.xml) · 定义查看游戏日志对话框的 XML 布局，包括 `HeadText`、`AdviceText` 等控件。

## 相关入口

- [对话框源码](../../../../Dialog/README.md)
