# 资源与外部内容管理

管理游戏资源及角色皮肤，分析并导入外部内容、家具包和模组更新。

## 文件说明

- [`CharacterSkinsManager.cs`](CharacterSkinsManager.cs) · 管理角色皮肤。主要入口包括 `IsBuiltIn`、`GetPlayerClass`、`GetFileName`。
- [`ContentManager.cs`](ContentManager.cs) · 合并资源索引并通过相应读取器加载、缓存游戏资源。
- [`ExternalContentManager.Analyze.cs`](ExternalContentManager.Analyze.cs) · 检查外部文件，识别资源类型和导入前所需的信息。
- [`ExternalContentManager.Import.cs`](ExternalContentManager.Import.cs) · 执行外部内容导入并处理安装位置及冲突。
- [`ExternalContentManager.cs`](ExternalContentManager.cs) · 为外部内容的类型识别、导入和访问提供共用 API。
- [`ExternalContentPreparation.cs`](ExternalContentPreparation.cs) · 外部内容导入准备，本地/远程资源通用。
- [`FurniturePacksManager.cs`](FurniturePacksManager.cs) · 管理家具 `Packs`。主要入口包括 `GetFileName`、`GetCreationDate`、`ImportFurniturePack`。
- [`ModUpdateImporter.cs`](ModUpdateImporter.cs) · 安装已校验的模组更新包，并在替换失败时保持原文件可恢复。
- [`ScmodArchiveReader.cs`](ScmodArchiveReader.cs) · scmod 归档读取器，把"游戏内置弱加密前缀 + 可选杂质前缀 + zip 归档"统一为普通 ZipArchive 视图，再按需读取根目录条目（如 modinfo.json）。

## 相关入口

- [资源访问](ContentManager.cs)
