# 方块注册、配方与贴图

管理运行时方块注册表、合成配方、方块图集及相关绘制数据。

## 文件说明

- [`BlockDrawDemand.cs`](BlockDrawDemand.cs) · 表达一次方块绘制对图形资源的请求。
- [`BlockRegistry.cs`](BlockRegistry.cs) · 按稳定资源 ID 与世界编号注册和查询方块，提供世界运行时使用的方块表。
- [`BlockTextureAtlas.cs`](BlockTextureAtlas.cs) · 维护方块图集和各纹理槽位对应的 UV 区域。
- [`BlockTextureFields.cs`](BlockTextureFields.cs) · 汇总方块贴图相关字段，供资源构建工具和游戏代码共享。
- [`BlocksTexturesManager.cs`](BlocksTexturesManager.cs) · 枚举、导入和加载可用方块贴图包。
- [`CraftingRecipesManager.cs`](CraftingRecipesManager.cs) · 加载合成和熔炼配方并根据材料查找匹配条目。

## 相关入口

- [方块注册表](BlockRegistry.cs)
- [合成配方](CraftingRecipesManager.cs)
