# 世界配置

| 文件 | 用途 |
| --- | --- |
| `010-Settings.yml` | 新建世界界面载入的游戏规则、环境、地形和联机设置 |
| `020-Palette.yml` | 新世界的 16 个初始调色板色位 |
| `030-Projects.yml` | 世界项目模板与子系统挂载 |
| `040-Loadouts.yml` | 玩家首次出生时的衣物与物品栏 |

- 按字段名填初始值。方块使用 `Blocks/` 中的资源 ID，游戏规则使用相应的枚举名称。
- 非创造模式在创建世界时应用该游戏模式的选项约束，包括地形模式、环境行为、昼夜和天气。
- 色位编号 0 至 15 各写一次。颜色名称由当前语言提供，颜色值按 RGB 顺序填写。新世界会把自定义颜色值存入存档。
- 读档时使用存档中的设置。修复当前格式的世界时读取 `Project.bak`。

## `010-Settings.yml`

```yaml
# 游戏规则
Gameplay:
  GameMode: Survival                         # Creative、Harmless、Survival、Challenging、Cruel 或 Adventure
  StartingPositionMode: Easy                 # 出生位置难度，Easy、Medium 或 Hard
  IsAdventureRespawnAllowed: true            # 冒险模式是否允许重生
  AreAdventureSurvivalMechanicsEnabled: true # 冒险模式是否启用生存机制
  AreSupernaturalCreaturesEnabled: true      # 是否启用超自然生物
  IsFriendlyFireEnabled: true                # 是否允许伤害其他玩家
  RecoveryFactor: 1                          # 睡眠时的疾病恢复倍率
  RandomSpawnPosition: false                 # 是否随机分配出生位置

# 环境与时间
Environment:
  EnvironmentBehaviorMode: Living           # Living 允许环境变化，Static 使用静态环境
  TimeOfDayMode: Changing                    # Changing、Day、Night、Sunrise 或 Sunset
  AreSeasonsChanging: true                   # 是否启用季节轮替
  YearDays: 24                               # 一年包含的游戏天数，正数
  TimeOfYear: MidSummer                      # 起始季节进度，盛夏或 [0, 1) 内的小数
  AreWeatherEffectsEnabled: true             # 是否启用天气效果
  DaySpeed: 1                                # 存档中的昼夜速度参数

# 地形
Terrain:
  TerrainGenerationMode: Continent           # Continent、Island、FlatContinent 或 FlatIsland
  IslandSize: [400, 400]                     # 岛屿在 X、Z 轴上的尺寸，正数
  BiomeSize: 1                               # 生物群系尺寸倍率，正数
  TerrainLevel: 64                           # 地形基准高度
  ShoreRoughness: 0.5                        # 海岸线粗糙度
  TerrainBlock: grass                        # 地形表层方块 ID
  OceanBlock: water                          # 海洋方块 ID
  TemperatureOffset: 0                       # 温度偏移
  HumidityOffset: 0                          # 湿度偏移
  SeaLevelOffset: 0                          # 海平面高度偏移

# 联机
Multiplayer:
  MaxOnlinePlayerCount: 20                   # 联机房间人数上限
  OpenToLan: false                           # 新世界初始的局域网开放选项
```

## `020-Palette.yml`

```yaml
Colors:                                      # 色位编号对应 [红, 绿, 蓝]，各通道为 0 至 255
  0: [255, 255, 255]                         # 白色
  1: [181, 255, 255]                         # 浅青色
  2: [255, 181, 255]                         # 粉红色
  3: [160, 181, 255]                         # 浅蓝色
  4: [255, 240, 160]                         # 黄色
  5: [181, 255, 181]                         # 浅绿色
  6: [255, 181, 160]                         # 鲑红色
  7: [181, 181, 181]                         # 浅灰色
  8: [112, 112, 112]                         # 灰色
  9: [32, 112, 112]                          # 青色
  10: [112, 32, 112]                         # 紫色
  11: [26, 52, 128]                          # 蓝色
  12: [87, 54, 31]                           # 棕色
  13: [24, 116, 24]                          # 绿色
  14: [136, 32, 32]                          # 红色
  15: [24, 24, 24]                           # 黑色
```

## `030-Projects.yml`

`030-Projects.yml` 定义新建世界使用的 `GameProject` 和它的父模板 `Project`。各子系统的 C# 类与参数在 [Subsystems](../Subsystems/README.md) 中维护。

```yaml
Projects:                         # 项目模板映射
  # 游戏项目
  GameProject:                    # 存档使用的项目模板名
    Inherit: Project              # 父项目模板名，省略时无父模板
    Subsystems:                   # 子系统列表，未列出的父级子系统继续继承
      - BlocksManager             # 用同名子系统模板挂载 BlocksManager
      - Views: GameWidgets        # 用 GameWidgets 模板挂载名为 Views 的子系统
```

## `040-Loadouts.yml`

`040-Loadouts.yml` 定义玩家首次出生时穿的衣物和物品栏里的物品。联机时由主机应用配置。重生时各套装部位为空，配置的物品数量为零。

- `Male` 和 `Female` 各有一套 `Default`，也可按顺序写多套皮肤变体。内置皮肤使用首个匹配的变体。自定义皮肤使用对应角色类别的默认套装。
- 衣物 ID 来自 `Clothes/`，物品的方块 ID 来自 `Blocks/`。每个部位的衣物按书写顺序由内到外穿戴，部位省略时为空。
- 物品栏槽位从 0 开始。每个槽位写一次。游戏模式未匹配时，该槽位的初始数量为零。

```yaml
Outfits:                                         # 首次出生使用的套装
  Male:                                          # 男性角色配置
    # 男性默认套装
    Default:                                     # 该角色类别的默认套装
      Head: { old_hat: _ }                      # 头部，衣物 ID 对应调色板颜色，_ 表示不染色
      Torso: { old_tank_top: _, old_shirt: 9 }   # 躯干，颜色范围 0 到 15
      Legs: { old_pants: 12 }                    # 腿部
      Feet: { cotton_socks: 6, leather_sandals: _ } # 脚部

    # 男性套装二
    Skin2:                                       # 变体 ID，每个角色类别内唯一
      BuiltInSkinContains: '2'                   # 内置皮肤名称须包含的文本，区分大小写
      Torso: { cotton_shirt: _, leather_jerkin: _ }
      Legs: { cotton_long_johns: 8 }
      Feet: { cotton_socks: 6, leather_sandals: _ }

  Female:                                        # 女性角色配置，套装字段与 Male 相同
    # 女性默认套装
    Default:
      Head: { cotton_fedora: 12 }
      Torso: { old_tank_top: 3, old_shirt: 3 }
      Legs: { old_pants: 12 }
      Feet: { cotton_socks: 6, leather_sandals: _ }

Inventory:                                       # 两类角色共用的初始物品栏
  # 熟鱼
  1:                                              # 槽位编号
    Block: cooked_fish                           # 物品的方块 ID
    Count: 1                                     # 正整数，省略时发放 1 件
    GameModes: [Creative, Harmless, Survival]     # 发放模式，省略时适用所有模式
```
