# 内容数据和校验

存放外部内容描述、内置资源校验、配置绑定和 YAML 读取逻辑。

## 文件说明

- [`ActiveExternalContentInfo.cs`](ActiveExternalContentInfo.cs) · 保存`Active` 外部内容信息。
- [`BuiltInResourceValidation.cs`](BuiltInResourceValidation.cs) · 验证内置资源包的配置、模板引用和游戏使用的资源。
- [`CommunityContentEntry.cs`](CommunityContentEntry.cs) · 表示社区内容条目。
- [`CommunityContentMode.cs`](CommunityContentMode.cs) · 定义社区内容可用的模式，包括 `Disabled`、`Strict`、`Normal`、`ShowAll`。
- [`ExternalContentEntry.cs`](ExternalContentEntry.cs) · 表示外部内容条目。
- [`ExternalContentType.cs`](ExternalContentType.cs) · 定义外部内容可用的枚举选项，包括 `Unknown`、`Directory`、`World`、`BlocksTexture`、`CharacterSkin`、`FurniturePack`。
- [`GameplayImpactLevel.cs`](../../../Survivalcraft.Simulation/Content/GameplayImpactLevel.cs) · 玩法影响等级，用于标识模组对游戏平衡性的影响程度。
- [`ResourceBindings.cs`](ResourceBindings.cs) · 读取 C# 特性声明，将资源或模板 ID 关联到游戏类型。
- [`UserInfo.cs`](UserInfo.cs) · 保存`User`信息。
- [`YamlClothingData.cs`](YamlClothingData.cs) · 保存`Yaml` 衣物数据。
- [`YamlCraftingRecipes.cs`](YamlCraftingRecipes.cs) · 实现`YamlCraftingRecipes`，提供 `Resolve`、`ResolvedRecipe`、`CreateLocalizedRecipe` 等入口。
- [`YamlCreatureSpawnRules.cs`](YamlCreatureSpawnRules.cs) · 定义`Yaml` 生物生成规则。
- [`YamlEggTypes.cs`](YamlEggTypes.cs) · 实现`Yaml` 蛋 `Types`，提供 `Apply` 等入口。
- [`YamlGameDatabase.cs`](YamlGameDatabase.cs) · 实现`Yaml` 游戏 `Database`，提供 `AddFile`、`Build` 等入口。
- [`YamlResourceDisplay.cs`](YamlResourceDisplay.cs) · 实现`Yaml` 资源 `Display`，提供 `TryGet`、`ValidateReferences` 等入口。

## 相关入口

- [发布资源校验](BuiltInResourceValidation.cs)
- [资源类型绑定](ResourceBindings.cs)
