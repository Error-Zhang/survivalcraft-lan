# 方块资源

`000-Display.yml` 设置创造物品栏与方块图鉴的分类和顺序。`000-AnimationRegions.yml` 设置方块图集的动画区域。`010-Terrain.yml` 等分类文件保存方块属性、配方和掉落。

## 通用

- 同类条目放在同一个 YAML 文件。`000-Display.yml` 配置分类和显示顺序，其他 YAML 声明属性，C# 提供默认值和运行逻辑。
- 每个条目使用稳定键。移动条目或修改显示名时保留原键。
- 按用途分组字段。字段说明集中在本 README，资源文件只保留条目名称注释。

## 方块

- 文件名使用 `三位数字-分类名.yml`。数字决定加载顺序，分类名用于组织文件，如 `010-Terrain.yml`、`110-Spawner Eggs.yml`。
- `000-Display.yml` 在分类外层写条目。小类开头写 10、20、30 等排序锚点，后续条目用 `_` 按声明顺序排列在两个锚点之间。
- 条目键使用全局唯一的小写下划线 ID，条目上方写中文名。C# 类用 `[BlockId("dirt")]` 绑定同一 ID。属性名使用 C# 字段名。
- 省略字段或填空字符串时，使用方块类的默认值。三维向量写成 `[X, Y, Z]`。
- 方块引用加引号。`'#'` 引用当前方块，`'#DirtBlock'` 引用指定 C# 类。
- `Appearance` 下的贴图字段按 [方块贴图规则](../../Assets/Textures/Blocks/README.md) 填写。

### 贴图动画

```yaml
Magma:                                  # 岩浆的三乘三动画区，逐行写贴图 ID
  - [magma_northwest_tile, magma_north_tile, magma_northeast_tile]
  - [magma_west_tile, magma_tile, magma_east_tile]  # 中心填给方块的 Appearance.Texture
  - [magma_southwest_tile, magma_south_tile, magma_southeast_tile]
Water:                                  # 水面动画区，使用相同的三乘三排列
  - [water_northwest_tile, water_north_tile, water_northeast_tile]
  - [water_west_tile, water_tile, water_east_tile]
  - [water_southwest_tile, water_south_tile, water_southeast_tile]
Fire:
  Id: fire_tile                         # 火焰方块引用的动画区域 ID
  Texture: transparent_tile             # 三个火焰动画格共用的源图 ID
```

### 显示配置

```yaml
Display:
  # 地形
  Terrain:
    # 泥土与地表
    dirt: 10
    soil: _
    grass: _
    # 岩石与基岩
    bedrock: 20
    limestone: _
  # 矿物
  Minerals:
    # 矿石
    coal_ore: 10
    copper_ore: _
```

大类使用英文键，上方写一行中文注释。每个小类上方写一行中文用途说明。小类开头写 10、20、30 等排序锚点，后续条目用 `_` 按声明顺序排列在两个锚点之间。修改分类或重排时编辑显示配置。

### 方块定义字段

```yaml
# 泥土
dirt:
  # 物品栏显示与分类。
  Catalog:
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
    # 此方块附带的行为子系统名称列表。
    Behaviors: ''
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
    # 物品的最大耐久。-1 表示无耐久限制。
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
    # 作为食物时的默认营养值。
    DefaultNutritionalValue: ''
    # 食用后引起生病的默认概率。
    DefaultSicknessProbability: ''
    # 食物类别。
    FoodType: ''
    # 开始腐坏所需的时间间隔。
    DefaultRotPeriod: ''
```

## 掉落

- 掉落写在 `Mining.Drops`。`Items` 每项用 `Block` 指定方块资源 ID，`self` 引用当前方块。`Items: []` 表示无物品掉落。
- `Count` 默认为 1，可写固定数量或两端都包含的整数范围 `[最少, 最多]`。小数表示整数部分加一次按小数部分判定的额外掉落。`Experience` 默认为 0，也可写小数。
- 互斥分支写在 `Alternatives`，各分支可填写 `Items`、`Experience` 和 `Debris`。前面的分支各写绝对概率 `Chance`，概率之和小于 1，最后一项省略 `Chance` 作为兜底。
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
