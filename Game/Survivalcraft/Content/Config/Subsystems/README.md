# 子系统模板

此目录按用途存放子系统模板、继承关系、C# 类和默认参数。

| 文件 | 用途 |
| --- | --- |
| `010-World.yml` | 世界信息、玩家、昼夜和天气 |
| `020-Simulation.yml` | 生物、方块扫描、存储、电路等模拟逻辑 |
| `030-Sound.yml` | 音频服务和材质音效 |
| `040-Block Behaviors.yml` | 方块行为 |
| `050-Rendering.yml` | 相机、绘制和后处理 |
| `060-Base.yml` | 子系统及方块行为基类 |

每个模板名只定义一次。名称和文件规则见 [模板规则](../README.md#模板规则)。

- C# 子系统类使用 `[SubsystemTemplate("Players")]` 绑定模板 ID `Players`。YAML 的模板键使用同一个 ID。
- 文件顶层可写 `DefaultInherit`，为该文件的子系统指定默认父模板。条目的 `Inherit` 优先。省略两者时继承 `Subsystem`。
- 只用于继承的模板写 `Abstract: true`。没有参数的具体模板写 `{}`。
- `Dependencies` 填项目中挂载的子系统名称数组，按数组顺序处理。省略时沿用父模板，`[]` 清空继承值。

`Projects` 通过名称挂载这些子系统。存档字段覆盖加载后的默认值。

## 模板示例

```yaml
Subsystems:                              # 子系统模板映射
  GameInfo:                              # 子系统模板名称
    WorldSeed: 0                         # 世界种子整数
    WorldName: ''                        # 世界名称
    TotalElapsedGameTime: !double 0      # 已经过的游戏时间，单位秒
  Players:
    Dependencies: [GameInfo, Terrain]    # 先加载这些子系统
```

## 参数参考

`IsOptional` 默认为 `false`，控制运行时缺少绑定类时能否跳过实例化。C# 特性中的 `OptionalMount` 控制内置项目是否必须挂载该模板。

```yaml
Subsystems:
  Pickables:
    Pickables: {}                   # 世界中的掉落物记录，默认空
  Spawn:
    Chunks: {}                      # 生成子系统维护的区块记录，默认空
  CreatureSpawn:
    CreatureSpawnRules: {}          # 代码注册规则的实例列表，内置自然生成规则写在 CreatureSpawns
  MovingBlocks:
    MovingBlockSets: {}             # 正在移动的成组方块，默认空
  PlayerStats:
    Stats: {}                       # 按玩家编号保存的统计，默认空
  Projectiles:
    Projectiles: {}                 # 世界中的投射物记录，默认空
  SignBlockBehavior:
    Texts: {}                       # 按告示牌位置保存正文、颜色和链接，默认空
  SaplingBlockBehavior:
    Saplings: {}                    # 待长成树木的树苗，默认空
  FurnitureBlockBehavior:
    FurnitureSets: {}               # 家具集合及其信息，默认空
    FurnitureDesigns: {}            # 家具设计及体素数据，默认空
  ExplosivesBlockBehavior:
    Explosives: {}                  # 已点燃且待爆炸的方块，默认空
  CollapsingBlockBehavior:
    CollapsingBlocks: {}            # 发生坍塌的方块记录，默认空
  EditableItemBlockBehavior:
    Items: {}                       # 可编辑物品使用的数据，按物品数据编号保存
    Blocks: {}                      # 已放置的可编辑方块数据，按坐标保存
```

以下列表保留常用参数的名称与含义。填写时将参数直接写在模板名下。

```text
# Subsystems 原有参数及其说明                            # 子系统默认值映射
  # 世界信息
  GameInfo:
    TerrainGenerationMode: Continent  # 地形生成模式，使用 TerrainGenerationMode 枚举名称
    EnvironmentBehaviorMode: Living   # 环境行为模式，使用 EnvironmentBehaviorMode 枚举名称
    TimeOfDayMode: Changing            # 昼夜模式，使用 TimeOfDayMode 枚举名称
    TerrainLevel: 64                   # 地形基准高度
    TotalElapsedGameTime: 0            # 累计游戏时间，单位为秒
    WorldSeed: 0                       # 生成器使用的整数种子
    GameMode: Challenging              # 游戏模式，使用 GameMode 枚举名称
    AreWeatherEffectsEnabled: true    # 是否启用天气效果
    WorldName: ''                      # 世界名称
    WorldSeedString: ''                # 创建世界时输入的原始种子字符串

  # 玩家
  Players:
    NextPlayerIndex: 1                 # 下一个玩家编号
    GlobalSpawnPosition: [0, 0, 0]    # 全局出生点，按 X、Y、Z 排列

  # 昼夜
  TimeOfDay:
    TimeOfDayOffset: 0                 # 昼夜周期偏移

  # 天气
  Weather:
    LightningIntensity: 0              # 闪电强度
    WeatherStartTime: 0                # 天气事件开始时间
    WeatherEndTime: 0                  # 天气事件结束时间
    FogStartTime: 0                    # 雾事件开始时间
    FogEndTime: 0                      # 雾事件结束时间

  # 区块扫描
  BlocksScanner:
    PollPass: 0                        # 扫描轮次
    PollPoint: [0, 0]                  # 当前区块内的扫描位置
    PollChunkCoordinates: [0, 0]      # 当前扫描的区块坐标

  # 腐坏
  RotBlockBehavior:
    LastRotTime: 0                     # 上次处理腐坏的时间
    RotStep: 0                         # 已推进的腐坏步数

  # 树叶检查
  WoodBlockBehavior:
    LeavesToCheck: ''                  # 待检查树叶坐标的序列化字符串

  # 磁石
  MagnetBlockBehavior:
    Magnets: ''                        # 磁石坐标的序列化字符串

  # 物品栏
  Inventories:
    NextInventoryIndex: 0              # 下一个物品栏编号

  # 电路
  Electricity:
    VoltagesByCell: ''                 # 按方块位置保存的电压数据字符串

  # 后处理
  Postprocessor: ''                    # 选用的后处理器

  # 声音材质
  SoundMaterials:
    FootstepSounds:                   # 脚步声组，键为材质名，值为音效目录
      MetalLadder: Audio/Footsteps/MetalLadder   # 金属梯
      WoodenLadder: Audio/Footsteps/WoodenLadder # 木梯
      Soft: Audio/Footsteps/Soft      # 软质材质
      Snow: Audio/Footsteps/Snow      # 雪
      Metal: Audio/Footsteps/Metal    # 金属
      Leaves: Audio/Footsteps/Plant   # 树叶
      Wood: Audio/Footsteps/Wood      # 木材
      Water: Audio/Footsteps/Water    # 水
      Squishy: Audio/Footsteps/Squishy # 湿软材质
      Sand: Audio/Footsteps/Sand      # 沙
      Plant: Audio/Footsteps/Dirt     # 植物
      Glass: Audio/Footsteps/Stone    # 玻璃
      Stone: Audio/Footsteps/Stone    # 石材
      Dirt: Audio/Footsteps/Dirt      # 泥土
    ImpactSounds:                     # 受击声组，键为材质名，值为音效目录
      Sand: Audio/Impacts/Dirt        # 沙
      Leaves: Audio/Impacts/Plant     # 树叶
      Soft: Audio/Impacts/Soft        # 软质材质
      Plant: Audio/Impacts/Plant      # 植物
      Wood: Audio/Impacts/Wood        # 木材
      Dirt: Audio/Impacts/Dirt        # 泥土
      Snow: Audio/Impacts/Dirt        # 雪
      Stone: Audio/Impacts/Stone      # 石材
      Glass: Audio/Impacts/Glass      # 玻璃
      Metal: Audio/Impacts/Metal      # 金属
```
