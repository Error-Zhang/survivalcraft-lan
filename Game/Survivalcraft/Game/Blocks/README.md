# 方块定义和绘制

加载内置及模组方块定义，构造注册表数据，并提供方块网格、绘制与掉落数据。

## 文件说明

- [`BlockColorsMap.cs`](BlockColorsMap.cs) · 根据气温、湿度等条件获得地形方块所需颜色。
- [`BlockDefinitionLoader.cs`](BlockDefinitionLoader.cs) · 读取 YAML 方块定义并把条目转换成可注册的方块数据。
- [`BlockDigMethod.cs`](BlockDigMethod.cs) · 枚举方块挖掘方式，供工具匹配及挖掘行为判断。
- [`BlockDropTable.cs`](BlockDropTable.cs) · 保存并按定义生成方块破坏后的掉落。
- [`BlockDropValue.cs`](BlockDropValue.cs) · 保存掉落物的方块值和数量。
- [`BlockGeometryGenerator.cs`](BlockGeometryGenerator.cs) · 为区块生成方块表面几何，计算绘制时使用的顶点数据。
- [`BlockIndexAllocator.cs`](BlockIndexAllocator.cs) · 为方块资源 ID 分配运行时编号，处理编号的占用与映射。
- [`BlockKindFactory.cs`](BlockKindFactory.cs) · 根据声明的方块类型创建具体方块实例。
- [`BlockMesh.cs`](BlockMesh.cs) · 储存可绘制的方块网格，支持从模型构建和变换网格。
- [`BlockMeshVertex.cs`](BlockMeshVertex.cs) · 保存方块网格的单个顶点及其渲染属性。
- [`BlockPlacementData.cs`](BlockPlacementData.cs) · 携带放置方块时要写入的方块值和命中的格面。
- [`BlockRegistration.cs`](BlockRegistration.cs) · 记录单个方块实例的注册信息。
- [`BlockRegistryLoader.cs`](BlockRegistryLoader.cs) · 按资源定义、内置类型及模组配置组装方块注册表。
- [`BlockRegistrySnapshot.cs`](BlockRegistrySnapshot.cs) · 保存一份方块注册表快照，供切换或恢复已经构建的注册状态。
- [`BlockRenderer.cs`](BlockRenderer.cs) · 把方块绘制到物品栏、手持视图等使用方块渲染的场景。
- [`BlocksTexturesCache.cs`](BlocksTexturesCache.cs) · 缓存方块贴图资源，减少重复加载和创建。
- [`BuiltInBlocks.cs`](BuiltInBlocks.cs) · 提供内置方块在当前世界方块表中的编号。
- [`DrawBlockEnvironmentData.cs`](DrawBlockEnvironmentData.cs) · 携带绘制方块所需的世界、光照和视角环境数据。
- [`DrawBlockMode.cs`](DrawBlockMode.cs) · 定义绘制方块可用的模式，包括 `World`、`FirstPerson`、`ThirdPerson`、`UI`。
- [`IEditableItemData.cs`](IEditableItemData.cs) · 约定可编辑物品数据的复制与字符串序列化行为。
- [`ModBlockDefinitions.cs`](ModBlockDefinitions.cs) · 管理模组提供的方块定义。
- [`SignData.cs`](SignData.cs) · 保存标牌文字、颜色等可编辑内容。
- [`YamlBlockDefinition.cs`](YamlBlockDefinition.cs) · 描述并读取 YAML 中的方块定义数据。
- [`YamlBlockDrops.cs`](YamlBlockDrops.cs) · 解析 YAML 的掉落条目并转换成游戏使用的掉落值。

## 相关入口

- [方块定义加载](BlockDefinitionLoader.cs)
- [运行时方块注册表](../../Managers/Blocks/BlockRegistry.cs)
