# 新建世界设置

| 文件 | 用途 |
| --- | --- |
| `010-Settings.yml` | 新建世界界面载入的游戏规则、环境、地形和联机设置 |
| `020-Palette.yml` | 新世界的 16 个初始调色板色位 |

- 按字段名填初始值。方块使用 `Blocks/` 中的资源 ID，游戏规则使用相应的枚举名称。
- 非创造模式在创建世界时应用该游戏模式的选项约束，包括地形模式、环境行为、昼夜和天气。
- 色位编号 0 至 15 各写一次。颜色名称由当前语言提供，颜色值按 RGB 顺序填写。新世界会把自定义颜色值存入存档。
- 读档时使用存档中的设置。旧存档的空色位按原版调色板解释。
- 修复世界时优先使用 `Project.bak`。旧版世界还有 `Chunks.dat` 时，可按首个区块的位置生成恢复用的 `Project.xml`，随后走存档升级流程。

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
