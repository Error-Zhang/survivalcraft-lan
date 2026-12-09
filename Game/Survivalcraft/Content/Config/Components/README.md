# 组件模板

此目录按用途存放组件模板、继承关系、C# 类和默认参数。

| 文件 | 用途 |
| --- | --- |
| `010-Base.yml` | 组件基类 |
| `020-AI.yml` | 寻路、追击、逃跑、觅食和结群 |
| `030-Creatures.yml` | 生命值、状态、音效和生成 |
| `040-Physics and Movement.yml` | 物理体、位置、移动、骑乘和受损 |
| `050-Inventory.yml` | 物品栏、容器、熔炉和衣物 |
| `060-Player and World.yml` | 玩家操作、界面、开场和方块实体 |
| `070-Rendering.yml` | 模型、动画和发光 |

每个模板名只定义一次。名称和文件规则见 [模板规则](../README.md#模板规则)。

C# 类使用 `[ComponentTemplate("Body")]` 绑定模板 ID `Body`。只用于继承的模板写 `Abstract: true`。实体的 `Components` 或 `Use` 引用模板 ID。

实体可在 `Components` 中覆盖组件参数。存档字段覆盖加载后的默认值。

## 模板示例

```yaml
Components:                         # 组件模板映射
  Body:                             # 组件模板名称
    Inherit: Frame                  # 父模板名，省略时继承 Component
    Mass: 10.0                      # 质量
    BoxSize: [1, 1, 1]              # 碰撞盒尺寸，按 X、Y、Z 顺序
    CanCrouch: false                # 是否允许蹲下
```

## 参数参考

`IsOptional` 默认 `false`。设为 `true` 后，如果运行时找不到绑定的类，实体可以跳过此组件。YAML 中挂载时仍须使用已定义的模板 ID。

```yaml
Components:
  CreatureSounds:
    CustomFootstepSounds:            # 材质 ID 对应此生物专用的脚步音效目录
      Stone: ''                      # 石质表面，空字符串沿用 SoundMaterials 的默认音效
      Wood: ''                       # 木质表面，规则同 Stone
  VitalStats:
    Satiation: {}                    # 按食物编号记录饱腹值，默认空
  Loot:
    LootOnFire: {}                   # 旧式组件参数的燃烧掉落映射，内置实体在实体条目中写 LootOnFire
  Inventory:
    Slots: {}                        # 物品槽映射，键为 Slot0 等槽位名，内容为 Contents 和 Count
```

以下列表保留常用参数的名称与含义。填写时将参数直接写在模板名下。

### `010-Base.yml`

```text
# Components 原有参数及其说明
  # 组件基类
  Component:
    LoadOrder: 0                                      # 组件初始化顺序，较小值先加载
```

### `020-AI.yml`

```text
# Components 原有参数及其说明
  # 游泳逃离
  SwimAwayBehavior:
    LowHealthToEscape: 0.33                           # 当生命值低于该值时逃跑

  # 追击
  ChaseBehavior:
    ChaseWhenAttackedProbability: 1                   # 生物受攻击时进行追逐的概率
    NightChaseTime: 10                                # 生物在夜间进行追逐的时间，以秒为单位
    DayChaseRange: 1.5                                # 生物在白天开始追逐的范围
    ChaseOnTouchProbability: 1                        # 如果被 AutoChaseMask 生物接触，开始追逐的概率
    DayChaseTime: 10                                  # 生物在白天进行追逐的时间，以秒为单位
    NightChaseRange: 1.5                              # 生物在夜间开始追逐的范围
    AutoChaseMask: 'LandOther, Bird'                  # 自动追击的生物分类标志，多个用逗号分隔
    ChaseNonPlayerProbability: 0                      # 生物在范围内追逐非玩家目标的概率，0到1

  # 避开玩家
  AvoidPlayerBehavior:
    DayRange: 16                                      # 白天发现玩家后的躲避距离
    NightRange: 8                                     # 夜间发现玩家后的躲避距离

  # 随机觅食
  RandomFeedBehavior:
    AutoFeed: true                                    # 如果为真，生物将自行随机进食

  # 搜寻玩家
  FindPlayerBehavior:
    DayRange: 0                                       # 白天检测距离
    MinRange: 8                                       # 搜寻玩家使用的最小距离参数
    NightRange: 64                                    # 夜间检测距离

  # 避火
  AvoidFireBehavior:
    DayRange: 0                                       # 白天检测火源的距离
    NightRange: 20                                    # 夜间检测火源的距离

  # 响应召唤
  SummonBehavior:
    IsEnabled: false                                  # 是否启用召集

  # 产蛋
  LayEggBehavior:
    LayFrequency: 0.004                               # 下蛋的大致频率，单位 1 个/秒

  # 逃跑
  RunAwayBehavior:
    LowHealthToEscape: 0.33                           # 当生命值低于该值时逃跑

  # 钻沙泥
  DigInMudBehavior:
    DigInBlockName: ''                                # 生物可以钻入的方块名称，如果不钻入则为空
    MaxDigInDepth: 0                                  # 最大钻入深度

  # 坐骑抗拒
  StubbornSteedBehavior:
    StubbornProbability: 0.005                        # 坐骑在装鞍有时变得顽固的概率，单位1/秒
    StubbornEndTime: 0                                # 结束顽固的时间

  # 嚎叫
  HowlBehavior:
    HowlSoundName: ''                                 # 嚎叫声音文件夹的名称

  # 结群
  HerdBehavior:
    AutoNearbyCreaturesHelp: false                    # 如果为真，当同一群落附近的生物受到攻击时，将自动攻击其攻击者
    HerdName: KaalusGlitch                            # 用于查找同种群成员以进行群居的标识符
    HerdingRange: 32                                  # 确定群落中心时搜索群落成员的最大距离

  # 注视
  StareBehavior:
    StareRange: 12                                    # 盯着目标的最大距离

  # 拾食
  EatPickableBehavior:
    FoodFactors:                                      # 食物标签及其偏好系数
      fruit: 0                                        # 生物有多喜欢水果，0到无穷大
      fish: 0                                         # 生物有多喜欢鱼，0到无穷大
      meat: 0                                         # 生物有多喜欢肉，0到无穷大
      bread: 0                                        # 生物有多喜欢面包，0到无穷大
      grass: 0                                        # 生物有多喜欢草和花，0到无穷大
```

### `030-Creatures.yml`

```text
# Components 原有参数及其说明
  # 生命状态
  VitalStats:
    Stamina: 1                                        # 耐力水平，0到1
    Wetness: 0                                        # 湿度，0到1
    Hunger: 1                                         # 饥饿储备，0到1
    Thirst: 1                                         # 水分，0到1
    Salt: 0.7                                         # 盐分负荷，0到1
    Nutrition: 0.5                                   # 长期营养，0到1
    Insomnia: 0                                       # 失眠程度，0到1
    Spirit: 0.7                                       # 精神，0到1
    Sanity: 0.7                                       # 理智，0到1
    Temperature: 12                                   # 体温，以世界温度单位表示

  # 生物
  Creature:
    LoadOrder: -1                                     # 组件初始化顺序，较小值先加载
    Description: '[Description:45]'                   # 生物的描述
    Category: 0                                       # 生物分类标志，使用 CreatureCategory 枚举
    DisplayName: '[DisplayName:99]'                   # 生物的名称
    ConstantSpawn: false                              # 生物是否使用恒定生成机制生成
    KillVerbs: killed                                 # 死亡消息使用的击杀动词，多个用逗号分隔

  # 生物音效
  CreatureSounds:
    PukeSound: ''                                     # 生物呕吐时播放的声音文件夹，如果没有则为空
    PainSound: ''                                     # 生物痛苦时播放的声音文件夹，如果没有则为空
    PainSoundMinDistance: 4                           # 痛苦声音的最小距离
    IdleSoundMinDistance: 2.5                         # 闲置声音的最小距离
    MoanSound: ''                                     # 生物呻吟时播放的声音文件夹，如果没有则为空
    CoughSound: ''                                    # 生物咳嗽时播放的声音文件夹，如果没有则为空
    RareIdleSoundMinDistance: 2.5                     # 稀有闲置声音的最小距离
    PukeSoundMinDistance: 4                           # 呕吐声音的最小距离
    SneezeSound: ''                                   # 生物打喷嚏时播放的声音文件夹，如果没有则为空
    MoanSoundMinDistance: 4                           # 呻吟声音的最小距离
    SneezeSoundMinDistance: 4                         # 打喷嚏声音的最小距离
    RareIdleSound: ''                                 # 播放生物稀有闲置声音的声音文件夹，如果没有则为空
    CoughSoundMinDistance: 4                          # 咳嗽声音的最小距离
    IdleSound: ''                                     # 播放生物闲置声音的声音文件夹，如果没有则为空
    AttackSound: ''                                   # 生物攻击时播放的声音文件夹，如果没有则为空
    AttackSoundMinDistance: 4                         # 攻击声音的最小距离
    RareIdleSoundProbability: 0.1                     # 发出稀有闲置声音代替正常闲置声音的概率

  # 生命值
  Health:
    Health: 1                                         # 生命值，0到1
    DeathTime: -1                                     # 死亡时间，如果未死则为-1
    AttackResilience: 10                              # 生物对攻击的抵抗力。伤害 = 武器威力 / 抵抗力
    FallResilience: 7.5                               # 生物对跌落的抵抗力，单位m/s。任何低于该速度的跌落都不会造成伤害
    CorpseDuration: 8                                 # 尸体消失的时间，0表示永不消失
    Air: 1                                            # 空气量，0到1
    BreathingMode: Air                                # 生物的呼吸模式
    CanStrand: false                                  # 生物在陆地上时是否会受到伤害
    FireResilience: 20                                # 生物对火的抵抗力。每秒伤害 = 1 / 抵抗力
    CauseOfDeath: ''                                  # 生物的死亡原因
    AirCapacity: 10                                   # 生物单次呼吸能维持的时间，以秒为单位
    HealFactor: 1                                     # 生物的愈合速度
    VoidDamageFactor: 1                               # 控制当生物位置过高或过低时受到的伤害
    AirLackResilience: 8.333                          # 生物无法呼吸时的死亡时间
    MagmaResilience: 0.5                              # 生物在岩浆中的死亡时间
    CrushResilience: 5                                # 控制生物被挤压时受到的伤害
    SpikeResilience: 10                               # 控制生物被尖刺、仙人掌和海胆刺伤时受到的伤害
    ExplosionResilience: 1                            # 控制生物被炸时受到的伤害

  # 着火
  OnFire:
    FireDuration: 0                                   # 剩余燃烧时间（秒），如果未着火则为 0

  # 生成与消失
  Spawn:
    AutoDespawn: true                                 # 实体是否自动消失
    DespawnTime: -1                                   # 开始消失的时间，如果不消失则为-1
    SpawnTime: -1                                     # 生成时间，如果尚未生成则为-1

  # 产奶
  Udder:
    MilkRegenerationTime: 300                         # 挤奶后再生牛奶的时间，以秒为单位
    LastMilkingTime: -1                               # 上次挤奶的时间，如果尚未挤奶则为-1

  # 变形
  Shapeshifter:
    NightEntityTemplateName: ''                       # 夜间变身到的实体模板名称，如果不变身则为空字符串
    DayEntityTemplateName: ''                         # 白天变身到的实体模板名称，如果不变身则为空字符串
    Probability: 0                                    # 该实体启用变身的概率（只在诞生时计算一次）

  # 生病
  Sickness:
    SicknessDuration: 0                               # 恶心剩余持续时间，以秒为单位

  # 流感
  Flu:
    FluDuration: 0                                    # 感冒剩余持续时间，以秒为单位
    FluOnset: 0                                       # 感冒发作时间，以秒为单位

  # 掉落
  Loot:
    LootDropped: false                                # 掉落物是否已掉落
```

### `040-Physics and Movement.yml`

```text
# Components 原有参数及其说明
  # 物理体
  Body:
    CanCrouch: false                                  # 身体是否可以蹲下以降低其碰撞箱高度
    Mass: 10                                          # 身体质量，单位 kg，用于碰撞计算
    MaxSmoothRiseHeight: 0.51                         # 平滑上升的最大高度
    WaterTurnSpeed: 0.05                              # 身体浸入水中时因水流而转动的程度，单位约为弧度/秒
    Velocity: [0, 0, 0]                               # 身体速度
    WaterDrag: [5, 4]                                 # 水阻力系数，单位 1/s，水平和垂直运动分开
    WaterSwayAngle: 0.025                             # 身体浸入水中时的摇摆程度，单位弧度
    WaterTurnAxis: [0, 1, 0]                          # 水流使物理体转动时使用的轴
    WaterSwayAxis: [1, 0, 0]                          # 物理体在水中摆动时使用的轴
    CanEmbedInIce: false                              # 身体是否可以嵌入冰中
    BoxSize: [1, 1, 1]                                # 身体碰撞箱的尺寸
    ParentBodyRotationOffset: [0, 0, 0, 1]            # 身体附着旋转偏移
    Density: 0.8                                      # 密度，单位 g/cm^3，用于浮力计算（水密度为 1）
    ParentBodyPositionOffset: [0, 0, 0]               # 身体附着位置偏移
    ParentBody: 'null:'                               # 附着目标的实体引用，'null:' 表示没有附着目标
    AirDrag: [0.25, 0.25]                             # 空气阻力系数，单位 1/s，水平和垂直运动分开

  # 空间变换
  Frame:
    Rotation: [0, 0, 0, 1]                            # Frame 的旋转
    Position: [0, 0, 0]                               # Frame 的位置

  # 移动
  Locomotion:
    FlySpeed: 6                                       # 飞行速度，单位 m/s，如果生物无法飞行则为 0
    WalkSpeedWhenTurning: 0.3                         # 转弯时强制生物行走的速度，0 表示不强制
    LookAutoLevelY: true                              # 垂直视线角度是否应自动水平
    LoadOrder: -1                                     # 组件初始化顺序，较小值先加载
    Roll: 0                                           # 翻滚角，单位弧度
    LookAutoLevelX: true                              # 水平视线角度是否应自动水平
    LadderSpeed: 2.5                                  # 梯子移动速度，单位 m/s，0 表示禁止进入梯子
    MinFrictionFactor: 0                              # 最小摩擦系数，无论地形如何
    SwimSpeed: 5                                      # 游泳速度，单位 m/s，如果生物无法游泳则为 0
    Heading: 0                                        # 偏航角，单位弧度
    LookSpeed: 8                                      # 观看速度，单位弧度/s
    InAirWalkFactor: 0.4                              # 生物在空中时通过行走控制移动的程度（如果为 1，将与正常行走相同）
    WalkSpeed: 4                                      # 最大行走速度，单位 m/s
    TurnSpeed: 4.5                                    # 转弯速度，单位弧度/s
    Pitch: 0                                          # 俯仰角，单位弧度
    IsCreativeFlyEnabled: false                       # 生物是否启用了创造模式飞行
    CreativeFlySpeed: 16                              # 创造模式飞行速度，单位 m/s，如果无法飞行则为 0
    AccelerationFactor: 1                             # 所有类型移动的加速度系数，人类为 1
    JumpSpeed: 4.5                                    # 跳跃速度，单位 m/s

  # 自动跳跃
  AutoJump:
    JumpStrength: 1                                   # 跳跃力度
    AlwaysEnabled: true                               # 自动跳跃是始终启用，还是使用设置中的值

  # 骑乘者
  Rider:
    RiderOffset: [0, 0, 0]                            # 骑乘者身体位置相对于坐骑位置的偏移量

  # 坐骑
  Mount:
    DismountOffset: [0, 0, 0]                         # 下马位置相对于上马位置的偏移量，X轴向两侧镜像
    MountOffset: [0, 0, 0]                            # 骑乘点的偏移量

  # 受损
  Damage:
    FallResilience: 7.5                               # 身体对跌落的抵抗力，单位m/s。任何低于该速度的跌落都不会造成伤害
    Hitpoints: 1                                      # 生命值，0到1
    DebrisTextureSlot: 4                              # 用于破坏碎片的材质槽索引
    AttackResilience: 10                              # 身体对攻击的抵抗力。伤害 = 武器威力 / 抵抗力
    DestructionSoundName: Audio/Impacts/Wood          # 破坏声音的名称
    FireResilience: 20                                # 身体对火的抵抗力。每秒伤害 = 1 / 抵抗力
    DebrisStrength: 1.5                               # 破坏碎片的强度
    DebrisScale: 1.5                                  # 破坏碎片的缩放比例
```

### `050-Inventory.yml`

```text
# Components 原有参数及其说明
  # 物品栏基础
  InventoryBase:
    SlotsCount: 0                                     # 物品栏槽位数量

  # 物品栏
  Inventory:
    SlotsCount: 26                                    # 物品栏槽位数量
    ActiveSlotIndex: 0                                # 激活槽位的索引

  # 创造物品栏
  CreativeInventory:
    ActiveSlotIndex: 0                                # 激活槽位的索引
    CategoryIndex: 0                                  # 创造模式物品栏的激活分类索引
    OpenSlotsCount: 26                                # 开放槽位的数量
    PageIndex: 0                                      # 创造模式物品栏的激活页码

  # 家具物品栏
  FurnitureInventory:
    FurnitureSet: ''                                  # 选定的家具包

  # 箱子
  Chest:
    SlotsCount: 16                                    # 物品栏槽位数量

  # 发射器
  Dispenser:
    SlotsCount: 8                                     # 物品栏槽位数量

  # 熔炉
  Furnace:
    FireTimeRemaining: 0                              # 剩余燃烧时间，以秒为单位
    HeatLevel: 0                                      # 熔炉当前热料等级

  # 衣物
  Clothing:
    Clothes:                                          # 各装备部位已穿衣物的序列化数据
      Legs: ''                                        # 腿部衣物列表
      Feet: ''                                        # 脚部衣物列表
      Torso: ''                                       # 躯干衣物列表
      Head: ''                                        # 头部衣物列表
    ShowClothedTexture: true                          # 是否启用穿衣贴图
    DrawClothedTexture: true                          # 是否绘制衣物到穿衣贴图
```

### `060-Player and World.yml`

```text
# Components 原有参数及其说明
  # 玩家
  Player:
    PlayerIndex: 1                                    # 玩家索引
    KillVerbs: 'murdered,killed'                      # 死亡消息使用的击杀动词，多个用逗号分隔

  # 玩家界面
  Gui:
    GamepadHelpMessageShown: false                    # 是否已显示手柄帮助消息
    KeyboardHelpMessageShown: false                   # 是否已显示键盘帮助消息

  # 睡眠
  Sleep:
    SleepStartTime: 0                                 # 生物入睡的时间，如果未睡觉则为 0
    AllowManualWakeUp: false                          # 是否允许手动唤醒

  # 采掘与交互
  Miner:
    AutoInteractRate: 0                               # 平均每秒自动与周围方块交互多少次
    AttackPower: 1                                    # 不使用武器时的攻击力
    HitInterval: 0.66                                 # 攻击间隔

  # 开场
  Intro:
    PlayIntro: false                                  # 是否播放介绍

  # 开场船只
  IntroShip:
    Heading: 0                                        # 船的航向（偏航角）

  # 方块实体
  BlockEntity:
    Coordinates: [0, 0, 0]                            # 实体的方块坐标

  # 名称
  Name: ''                                            # 实体名称
```

### `070-Rendering.yml`

```text
# Components 原有参数及其说明
  # 模型基础
  Model:
    PrepareOrder: 0                                   # 模型准备绘制的顺序
    BoundingSphereRadius: 2                           # 用于可见性剔除的包围球半径
    ModelScale: 1                                     # 模型缩放倍率
    Transparent: 1                                    # 模型渲染的透明度参数，1 为完全不透明
    ModelName: ''                                     # 模型名称
    CastsShadow: false                                # 是否投射阴影
    TextureOverride: ''                               # 模型上使用的纹理，如果使用模型内纹理则为空字符串
    AnimationConfigName: ''                           # 动画配置 ID
    DisableAnimation: false                           # 是否关闭模型动画
    DisableDrawing: false                             # 是否禁用模型绘制
    VisibleInFppCamera: false                         # 是否允许第一人称相机绘制该模型

  # 生物模型
  CreatureModel:
    CastsShadow: true                                 # 是否投射阴影

  # 人形模型
  HumanModel:
    WalkAnimationSpeed: 1                             # 行走动画速度，单位为循环次数/米
    WalkLegsAngle: 0.5                                # 腿部动画角度，单位弧度
    WalkBobHeight: 0.05                               # 生物行走时的摆动高度，单位米
    AnimationConfigName: Human             # 动画配置 ID
    BaseInhandItemOffset: [0.05, 0.05, -0.56]         # 手持物应用的基础位置偏移，按 X、Y、Z 排列
    BaseInhandItemRotation: [0, 0, 0]                 # 手持物应用的基础旋转偏移，按 X、Y、Z 排列

  # 鸟类模型
  BirdModel:
    BoundingSphereRadius: 1                           # 用于可见性剔除的包围球半径
    WalkAnimationSpeed: 1                             # 行走动画速度，单位为循环次数/米
    FlyAnimationSpeed: 1                              # 飞行动画速度
    PeckAnimationSpeed: 2                             # 啄食动画速度，单位周期/秒
    WalkBobHeight: 0                                  # 生物行走时的摆动高度，单位米
    AnimationConfigName: Bird              # 动画配置 ID

  # 不会飞行的鸟类模型
  FlightlessBirdModel:
    WalkLegsAngle: 0.55                               # 腿部动画角度，单位弧度
    WalkAnimationSpeed: 1                             # 行走动画速度，单位为循环次数/米
    WalkBobHeight: 0.025                              # 生物行走时的摆动高度，单位米
    AnimationConfigName: FlightlessBird    # 动画配置 ID

  # 鱼类模型
  FishModel:
    HasVerticalTail: false                            # 鱼是否有垂直摆动的尾巴
    SwimAnimationSpeed: 1                             # 游泳动画速度
    BoundingSphereRadius: 1                           # 用于可见性剔除的包围球半径
    AnimationConfigName: Fish              # 动画配置 ID

  # 四足模型
  FourLeggedModel:
    CanterLegsAngleFactor: 1.5                        # 奔跑步态的腿部摆动角度倍率
    CanCanter: true                                   # 生物是否可以慢跑
    UseCanterSound: true                              # 慢跑时使用慢跑声音还是正常步声
    WalkFrontLegsAngle: 0.55                          # 前腿动画角度，单位弧度
    WalkHindLegsAngle: 0.4                            # 后腿动画角度，单位弧度
    WalkBobHeight: 0.025                              # 生物行走时的摆动高度，单位米
    WalkAnimationSpeed: 1                             # 行走动画速度，单位为循环次数/米
    CanTrot: false                                    # 生物是否可以小跑
    MoveLegWhenFeeding: false                         # 进食时模型是否应移动前腿
    AnimationConfigName: FourLegged        # 动画配置 ID

  # 外层衣物模型
  OuterClothingModel:
    PrepareOrder: 1                                   # 模型准备绘制的顺序

  # 第一人称模型
  FirstPersonModel:
    HandModelName: ''                                 # 手部模型名称

  # VR 手部模型
  VrHandsModel:
    VrHandModelName: ''                               # 手部模型名称

  # 发光眼睛
  GlowingEyes:
    GlowingEyesOffset: [0, 0, 0]                      # 发光眼睛相对于头部的偏移
    GlowingEyesColor: [0, 0, 0, 0]                    # 发光眼睛的颜色，如果没有发光眼睛则为透明
```
