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

每个模板名只定义一次。名称和文件规则见 [数据库资源规范](../Database/README.md)。

`Projects` 通过名称挂载这些子系统。存档字段覆盖加载后的默认值。

## 模板示例

```yaml
Subsystems:                                # 子系统模板映射
  GameInfo:                                  # 子系统模板名称
    Folder: Subsystems/Gameplay             # 运行时目录，省略时位于根目录
    Inherit: Subsystem                       # 父子系统模板名，省略时无父模板
    Description: "世界信息"                   # 可选说明，也支持本地化键
    Parameters:                             # 子系统构造用的类名和默认参数
      Class: Game.SubsystemGameInfo           # C# 子系统类
      WorldSeed: 0                            # 世界种子整数
      WorldName: ""                           # 世界名称
      TotalElapsedGameTime: !double 0         # 已经过的游戏时间，单位秒
```

## 常用参数参考

以下列表保留常用参数的名称与含义。填写时将字段放入模板的 `Parameters`。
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
