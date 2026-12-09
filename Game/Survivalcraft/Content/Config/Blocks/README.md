# 方块资源

`010-Terrain.yml` 等文件定义方块。YAML 条目键是存档、配方及代码使用的资源 ID。

- 常规方块在 YAML 内写 `Kind`，例如 `Cube`、`Flat`、`Stairs` 和 `Slab`。用 `Parameters.Paintable: true` 为 `Cube` 启用染色。加载器为每个资源 ID 创建独立实例。
- 台阶、食物和门等实现通过 `Parameters` 读取各自的参数。例如台阶的 `FullBlock: basalt` 指向可叠成的完整方块。食物用 `SpoilsInto` 和可选的 `SpoilsIntoData` 声明腐坏产物。
- 使用通用工具模型的物品填写 `Kind: Tool`，并用 `Parameters.Model` 指定模型资源，例如 `Models/Axe`。模型需提供 `Handle` 和 `Head` 两个网格，贴图由 `Appearance` 配置。
- 专用逻辑由 C# 类实现。类用 `[BlockId("dirt")]` 绑定 YAML 条目，条目省略 `Kind`。
- `[BlockConfig]` 标记的属性组自动读取同名 YAML 段和字段。省略字段或填写空字符串时使用默认值。向量写成 `[X, Y, Z]`，颜色可以写成 `[R, G, B]` 或 `[R, G, B, A]`。
- 游戏运行时只读取已加载的属性。方块是否可使用由当前世界注册的 `OnUse` 行为决定，`Interaction.PriorityUse` 控制使用动作的优先级。
- `Interaction.Behaviors` 按执行顺序列出世界模板中的子系统挂载名，例如 `[RotBlockBehavior, BucketBlockBehavior]`。资源校验会检查名称是否存在、是否重复，以及对应子系统是否为方块行为。
- 内置方块的固定绑定写在各自的 YAML 条目中。楼梯等按类型发现方块的行为可通过 C# 的 `HandledBlocks` 注册，排在配置的行为之后。
- 背包、地形和联机会保存当前世界的运行时编号。新增方块的编号由注册表分配，跨方块引用填写资源 ID。
- `000-Display.yml` 声明创造物品栏和图鉴的分类显示顺序。条目的默认分类来自文件名，`Catalog.Category` 可覆盖分类，`Catalog.Order` 可覆盖条目顺序。默认顺序取文件和条目的声明顺序。
- `000-AnimationRegions.yml` 声明动画图集区域。水和岩浆各用三行三列贴图 ID，中心 ID 是对应方块的 `Appearance.Texture`。火焰的 `Id` 是对应方块的 `Appearance.Texture`，`Texture` 是三个动画格共用的源图。
- `Appearance` 下的贴图字段按[方块贴图规则](../../Assets/Textures/Blocks/README.md)填写。
- `Lang/*.json` 中的方块语言键可用 `资源ID:数据值`，例如 `copper_ore:0`。

### 方块定义字段

```yaml
# 泥土
dirt:
  # 物品栏显示与分类。
  Catalog:
    # 分类默认取文件名。Order 默认取条目声明顺序。
    Category: Terrain
    Order: 1
    # 默认显示名，留空时由方块类和语言资源决定。
    DefaultDisplayName: ''
    # 创造模式默认物品的方块数据值。
    DefaultCreativeData: 0

  # 贴图、图标、手持姿态与声音。
  Appearance:
    # 默认贴图 ID，六面共用。
    Texture: dirt_tile
    # 是否按透明方块处理。
    IsTransparent: false
    # 相邻位置是同类方块时是否仍生成接触面。
    GenerateFacesForSameNeighbors: false
    # 破坏此方块时的碎屑粒子缩放倍数。
    DestructionDebrisScale: 1
    # 图标中方块模型的位置偏移，顺序为 X、Y、Z。
    DefaultIconBlockOffset: [0, 0, 0]
    # 物品图标观察位置的偏移，顺序为 X、Y、Z。
    DefaultIconViewOffset: [1, 1, 1]
    # 物品图标的显示缩放倍数。
    DefaultIconViewScale: 1
    # 第一人称手持模型的缩放倍数。
    FirstPersonScale: 0.4
    # 第一人称手持模型的位置偏移。
    FirstPersonOffset: [0.5, -0.5, -0.6]
    # 第一人称手持模型的旋转角度。
    FirstPersonRotation: [0, 40, 0]
    # 角色手部模型中的物品缩放倍数。
    InHandScale: 0.3
    # 角色手部模型中的物品位置偏移。
    InHandOffset: [0, 0.12, 0]
    # 角色手部模型中的物品旋转角度。
    InHandRotation: [0, 0, 45]
    # 用于匹配声音的材质名称。
    DefaultSoundMaterialName: Dirt

  # 方块行为、放置和交互。
  Interaction:
    # 方块行为列表，按声明顺序执行。省略或填写空列表都表示没有配置行为。
    Behaviors: []
    # 是否可以作为方块放置到世界中。
    IsPlaceable: true
    # 放置方块时的射线是否可以穿过。
    IsPlacementTransparent: false
    # 默认是否可以交互。
    DefaultIsInteractive: false
    # 是否支持在游戏中编辑方块数据。
    IsEditable: false
    # 是否可被拾取逻辑直接收集。
    IsGatherable: false
    # 在此方块上睡觉的适宜度。
    SleepSuitability: 0.5

  # 碰撞、流体和运动。
  Physics:
    # 是否参与实体碰撞。
    IsCollidable: true
    # 碰撞时是否需要触发方块行为。
    HasCollisionBehavior: false
    # 实体卡在该方块内时是否具有致死效果。
    KillsWhenStuck: false
    # 是否阻挡流体流动。
    IsFluidBlocker: true
    # 方块的摩擦系数。
    FrictionFactor: 1
    # 方块密度，用于相关物理计算。
    Density: 3
    # 是否阻止角色遇到此方块时自动跳跃。
    NoAutoJump: false
    # 是否禁用越过此方块时的平滑抬升。
    NoSmoothRise: false

  # 光照、发光与阴影。
  Lighting:
    # 方块投射阴影的强度。
    DefaultShadowStrength: 15
    # 光通过该方块时的额外衰减。
    LightAttenuation: 0
    # 方块默认发出的光照等级。
    DefaultEmittedLightAmount: 0
    # 方块对地表物体阴影的强度系数。
    ObjectShadowStrength: 1

  # 挖掘方式、工具要求和掉落。
  Mining:
    # 挖掘射线是否可以穿过。
    IsDiggingTransparent: false
    # 挖掘方法，决定使用铲掘、采石或砍伐等工具能力。
    DigMethod: Shovel
    # 方块的挖掘抗性。数值越高通常越难挖。
    DigResilience: 1.5
    # 获得掉落所需的最低工具等级。
    RequiredToolLevel: 0
    # 掉落物使用当前方块 self 或方块资源 ID。单项数量默认 1，经验默认 0。
    Drops:
      Items:
        - Block: self
      Experience: 0.005

  # 合成标识、堆叠和复制。
  Item:
    # 合成配方匹配此方块时使用的名称。
    CraftingId: dirt
    # 一个物品格内的最大堆叠数量。
    MaxStacking: 40
    # 是否禁止通过复制方块功能获得。
    IsNonDuplicable: false

  # 工具能力和耐久。
  Tool:
    # 作为工具铲掘时的效率。
    ShovelPower: 1
    # 作为工具采石时的效率。
    QuarryPower: 1
    # 作为工具砍伐时的效率。
    HackPower: 1
    # 用作工具时提供的工具等级。
    ToolLevel: 1
    # 使用该物品所需的玩家等级。
    PlayerLevelRequired: ''
    # 物品的最大耐久。-1 表示无耐久限制，上限由方块类型分配的耐久位数决定。
    Durability: -1

  # 近战和投射物属性。
  Combat:
    # 用作近战武器时的默认攻击力。
    DefaultMeleePower: 1
    # 用作近战武器时的默认命中概率。
    DefaultMeleeHitProbability: ''
    # 用作投射物时的默认攻击力。
    DefaultProjectilePower: 1
    # 物品抵抗投射碰撞损坏的能力。
    ProjectileResilience: 1
    # 手持此物品时是否可以瞄准。
    IsAimable: false
    # 用作投射物时是否可以插在命中的表面上。
    IsStickable: false
    # 投射物模型是否朝向飞行方向。
    AlignToVelocity: false
    # 用作投射物时的速度参数。
    ProjectileSpeed: 0
    # 投射物飞行速度的阻尼系数。
    ProjectileDamping: ''
    # 投射物尖端相对模型原点的偏移。
    ProjectileTipOffset: 0
    # 投射物命中时是否解体。
    DisintegratesOnHit: false
    # 投射物插入命中表面的概率。
    ProjectileStickProbability: 0.9

  # 热量、燃料和燃烧。
  Fire:
    # 用作燃料时的热量等级。
    FuelHeatLevel: 0
    # 用作燃料时的燃烧持续时间。
    FuelFireDuration: 0
    # 方块提供的默认热量。
    DefaultHeat: ''
    # 方块着火后的持续时间。
    FireDuration: 0

  # 抗爆、爆炸和爆炸掉落。
  Explosion:
    # 方块抵抗爆炸破坏的能力。
    ExplosionResilience: 25
    # 物品爆炸时的默认压力。
    DefaultExplosionPressure: ''
    # 物品爆炸时是否会引燃周围。
    DefaultExplosionIncendiary: ''
    # 爆炸破坏该方块时是否优先保留掉落物。
    ExplosionKeepsPickables: ''

  # 食物类别、营养和腐坏。
  Food:
    # 热量。
    Energy: ''
    # 水分，可为负数。
    Water: ''
    # 盐分摄入，会影响口渴和耐力恢复。
    Salt: ''
    # 饱腹度。
    Satiety: ''
    # 综合营养值。
    Nutrition: ''
    # 食用安全度，范围为 0 到 1。
    Safety: ''
    # 腐败速率，每次腐败轮询增加的腐败量。
    SpoilRate: ''
    # 单位重量。
    Mass: ''
    # 食用时间。
    ConsumeTime: ''
    # 以逗号分隔的材料标签。
    Tags: ''
```

## 掉落

- 掉落写在 `Mining.Drops`。`Items` 每项用 `Block` 指定方块资源 ID，`self` 引用当前方块。`Items: []` 表示无物品掉落。
- `Count` 默认为 1，可写固定数量或两端都包含的整数范围 `[最少, 最多]`。小数表示整数部分加一次按小数部分判定的额外掉落。`Experience` 默认为 0，也可写小数。
- 互斥分支写在 `Alternatives`，各分支可填写 `Items`、`Experience` 和 `Debris`。前面的分支各写绝对概率 `Chance`，概率之和小于 1，最后一项省略 `Chance` 作为兜底。
- 图鉴显示各掉落分支按概率计算的平均经验值。
- 状态由方块类计算。掉落项的 `Data` 可指定固定状态，省略时使用方块类计算的状态或 0。工具门槛沿用 `Mining.RequiredToolLevel` 和方块类现有的条件判断。
- `Debris` 控制破坏碎屑，省略时沿用方块类的默认行为。

## 蛋类型

`EggTypes` 只写在 `egg` 条目下。蛋的类型编号对应方块数据中的类型位，修改编号会改变已有蛋的含义。

```yaml
egg:
  EggTypes:
    - Id: 0                            # 类型编号，范围 0 到 4095，同一列表内唯一
      Creature: Seagull                # Entities 中定义的实体模板名称
      ShowEgg: true                    # 是否向创造物品栏添加该类型的蛋，营养值大于 0 时也添加熟蛋
      DisplayName: '[DisplayName:84]'  # 蛋名称或语言资源占位符
      NutritionalValue: 0.3            # 食用普通蛋时的营养值
      Texture: slot_147_tile           # 图集中的贴图 ID
      Color: [255, 255, 255, 255]      # 染色分量，按 RGB 或 RGBA 填写，省略 A 时为 255
      ScaleUV: [1, 1]                  # 蛋模型的 U、V 贴图坐标缩放
      SwapUV: false                    # 是否交换 U、V 贴图坐标
      Scale: 1.0                       # 蛋模型的缩放
```

## 配方

- 配方写在产物方块的 `Recipes` 下。配方键使用小写下划线名称，在全部内置方块中唯一。
- 产物就是声明配方的方块。按需填写 `ResultData`、`ResultCount`、`RequiredHeatLevel` 和 `RequiredPlayerLevel`。
- `Ingredients` 每行最多三格，共一到三行。填 `CraftingId` 或带数据值的原料名，空格写 `null`。
- 产量和玩家等级默认 1，热量默认 0，描述默认 `'[0]'`。`Remains` 填返还物的方块资源 ID，如 `empty_bucket`。需要指定状态时写 `'方块ID:数据值'`。`RemainsCount` 默认 1。
- `Order` 可指定配方加载顺序，省略时按文件和条目顺序加载。`DisplayOrder` 决定图鉴排序，默认 0。`Description` 填描述或语言占位符，`Message` 填配方提示。
