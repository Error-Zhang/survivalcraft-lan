# 方块开发规范

本体与模组共用 YAML 格式、资源编号分配、配方和掉落绑定。开发一个方块时，先选择已有的 `Kind`，再配置属性和行为。新的玩法由独立的行为、能力接口或专用方块类实现。

## 各部分的职责

| 位置 | 职责 |
| --- | --- |
| `Blocks/*.yml` | 定义资源身份、分类、贴图、模型参数、物品属性、行为挂载、掉落和配方。 |
| `Block` 与共享形状 | 提供方块身份、已加载属性和通用入口。共享形状负责渲染几何、碰撞盒、放置结果等随方块值变化的规则。 |
| `BlockTextureSlots` | 接收加载器解析后的贴图槽，处理默认贴图、面、部件和变体之间的回退。方块根据状态选变体。 |
| `BlockDropTable` | 执行 YAML 的掉落、数量、经验和碎屑规则。方块把需要保留的状态传入 `Drops.AddStateDrops`。 |
| `BlockDamageLayout` 与 `BlockDurability` | 校验耐久配置、读写方块值中的损伤位，并处理物品磨损与损坏结果。 |
| `BlockCollision` | 根据方块提供的碰撞盒或交互盒计算最近命中，供地形、移动方块和粒子调用。 |
| `BlockRenderer` | 提供方块绘制、贴图坐标和渲染批次容量。方块表发布时清理当前世界的绘制缓存。 |
| `BlockFood` 与 `IBlockFood` | 默认从 YAML 的 `Food` 读取数值。鸡蛋、南瓜等有状态的食物用接口计算营养和腐坏周期。 |
| `IPlantSupport` 与 `IPistonMovable` | 方块按需提供种植支持或特殊的活塞移动规则。活塞子系统负责普通方块的移动判定。 |
| 能力接口 | 给确实具备某项能力的实现接入对应模块。已有接口包括 `IPaintableBlock`、`IClothingBlock`、`IFurnitureAppearance`、`IBlockModelProvider` 和两类动态配方接口。 |
| `SubsystemBlockBehavior` | 实现依赖当前世界的玩法，例如响应邻接变化、与玩家交互、修改地形或生成掉落物。通过 YAML 的 `Interaction.Behaviors` 按顺序挂载，行为用 `CanUse` 判断当前是否允许使用。 |
| `BlockIndexAllocator` | 恢复世界保存的编号，为新增资源分配空余编号。 |
| `BlockKindFactory` | 根据 `Kind` 创建共享形状，由每个工厂声明所需参数和方块引用。 |
| `BlockDefinitionLoader` | 用本次分配出的编号校验并组装 YAML 属性、掉落和配方。各处资源引用共用同一份 ID 与旧名映射。 |
| `BlockRegistryLoader` | 搜集本体和模组定义，分配编号，解析引用并验证待发布的方块表。 |
| `BlockRegistry.Current` 与 `SubsystemBlocksManager` | 提供当前世界的只读方块表。世界子系统保存编号对应表。 |

方块实例由同类所有地形格与物品栈共享。单个方块的朝向、染色等放在方块值的 Data 中，世界内的额外状态交给对应子系统。资源身份通过 `BlockRegistry.Current.GetBlockIndexById` 查询，运行时值用 `Terrain.MakeBlockValue` 构造。跨存档和模组的引用使用资源 ID。

需要调整创造模式分类顺序的模组可以重写 `ModLoader.ConfigureBlockCategories`。游戏在方块初始化后收集分类，应用模组调整并发布最终列表。

YAML 中的方块属性只写需要覆盖的值。省略字段使用 `BlockProperties` 中的默认值，目录分类和排序也可由配置文件推导。属性组中的空占位和空行为列表可直接省略。配方同样可省略默认字段，比如产量为 `1` 时省略 `ResultCount`，无需加热时省略 `RequiredHeatLevel`。

## 声明一个方块

本体条目放在 `Game/Survivalcraft/Content/Config/Blocks/编号-分类.yml` 中。使用三位编号，`000-` 留给公共配置。可用分类由 `000-Display.yml` 列出。模组将条目放在 `.scmod` 的 `Assets/Blocks/<PackageName>/编号-分类.yml` 中，用 `<PackageName>:<方块名>` 作为资源 ID。分类沿用游戏已有分类，`Catalog.Category` 可以覆盖文件名指定的分类。

下例可直接加入 `example.blocks` 模组的 `Assets/Blocks/example.blocks/010-Construction.yml`。

```yaml
'example.blocks:painted_tile':
  Kind: Cube
  Parameters:
    PaintStateVersion: 1
  Catalog:
    DefaultDisplayName: Painted Tile
  Appearance:
    Texture: planks_tile
    Variants:
      Painted:
        Texture: slot_023_tile
  Interaction:
    CanBeBuiltIntoFurniture: true
  Mining:
    Drops:
      Items:
        - Block: self
  Item:
    CraftingId: 'example.blocks:painted_tile'
  Recipes:
    make_tile:
      ResultPaint: 6
      Ingredients:
        - [planks]
```

`.scmod` 的根目录包含声明同一 `PackageName` 的 `modinfo.json` 和 `Assets` 目录。上例只需要资源，使用 `planks_tile` 等现有图集资源。自定义方块贴图按项目图集规则打包。模组的 `CraftingId` 建议带包名前缀，原料中的状态值放在最后一个冒号后，例如 `'example.blocks:glazed_tile:13'`。配方中的 `ResultPaint` 可直接指定染色结果，由方块负责写入当前状态编码。

新增共享形状时，为它添加一个 `Kind`。已有形状无法承载的逻辑可以用专用类，并在 C# 类上声明 `[BlockId("example.blocks:custom_tile")]`，在相同 ID 的 YAML 条目省略 `Kind`。模型方块实现 `IBlockModelProvider`，由同一份 `BlockModelReference` 提供运行时模型名和打包校验所需的网格名。需要世界事件时，模组通过 `ModLoader.ConfigureDatabase` 将行为挂载到 `GameProject`，再把挂载名写入方块 YAML。具体的 YAML 字段见 [方块资源说明](../Game/Survivalcraft/Content/Config/Blocks/README.md)。

火柴使用 `Kind: Flat`、`Interaction.Behaviors` 和 `Interaction.PriorityUse` 完成定义。铁锤只能在创造模式扫描家具，这个世界规则由 `SubsystemHammerBlockBehavior.CanUse` 处理。专用形状从 `Textures` 读取贴图槽，需要按状态切换贴图时调用 `GetVariantSlot`、`GetNamedFaceSlot` 或 `GetPartSlot`。需要定制耐久位布局时覆盖 `DamageLayout`，由加载器按布局校验 `Tool.Durability`。

## 发布新版本

- 新增资源时选择新 ID。已有世界按保存的 `BlockIds` 恢复编号，新方块分配空余编号。
- 重命名资源时在新条目上加入 `FormerIds`，保留同命名空间下已发布过的旧 ID。注册表在读存档和家具包时解析这些旧 ID，新保存的数据使用当前 ID。
- 修改状态布局时保留旧编码的读取能力，把新编码留给新创建或更新的值。两种状态编码必须可区分。立方体的 `Parameters.PaintStateVersion` 挂载染色能力并选择写入布局。采用版本 2 时，新配方、染色和同类方块的采集掉落会用新版编码写入颜色。
- 联机客户端和主机使用同一版模组。客户端按主机的世界编号表解释方块数据。

## 验证

先构建 Windows 包并检查本体资源。检查模组时，把待验证的 `.scmod` 和所依赖的包按加载顺序传给同一个验证入口。

```powershell
dotnet build Game/Survivalcraft.Windows/Survivalcraft.Windows.csproj -c Release -t:ValidateResources
dotnet Game/Survivalcraft.Windows/bin/Release/net10.0-windows/win-x64/Survivalcraft.dll --validate-resources .\example.blocks.scmod
dotnet test tests/Survivalcraft.Test/Survivalcraft.Test.csproj -c Release --filter 'FullyQualifiedName~BlockDevelopmentTest'
```

验收用例把两个 YAML 版本打包成真实的 `.scmod`。第一版放置、染色并保存样例方块，同时把它放进玩家背包和家具包。第二版新增另一个方块而改变默认分配顺序，通过 `FormerIds` 重命名原方块，并修改其染色布局。用例重新打开旧世界，检查地形、背包、家具包、掉落和配方，再连接局域网客户端确认同一个染色方块。 [第一版 YAML](../tests/Survivalcraft.Test/Fixtures/BlockDevelopment/010-Construction-v1.yml) [第二版 YAML](../tests/Survivalcraft.Test/Fixtures/BlockDevelopment/010-Construction-v2.yml)
