# 生物自然生成

此目录配置生物自然出现的环境、权重、实体模板和数量。

| 文件 | 用途 |
| --- | --- |
| `010-Surface.yml` | 地表动物和常见鸟类 |
| `020-Caves.yml` | 洞穴动物 |
| `030-Water.yml` | 水域动物 |
| `040-Constant.yml` | 已探索区块的补充生成 |
| `050-Surface Birds.yml` | 鸽子和麻雀，保留原有抽选顺序 |

文件名使用 `NNN-English Name.yml`，编号按 `010`、`020`、`030` 递增。加载时按文件名排序，同文件内按书写顺序加载。
规则 ID 跨文件唯一，沿用已有英文名称。每条规则上方仅写一行中文名称注释，省略默认值。
方块引用使用 `Blocks/` 中的资源 ID。实体引用使用 `Entities/` 或模组中已注册的实体模板名。加载生成规则时会检查引用，错误消息包含文件、规则 ID 和字段路径。
单实体规则直接用实体 ID 作为规则 ID 时可省略 `Entity`。规则 ID 与实体 ID 不同时填写 `Entity`。

```yaml
# 地表单种生物示例
Duck:                                 # 规则 ID，省略 Entity 时生成同名实体
  Location: Surface                   # 候选点类型，Surface（默认）、Cave 或 Water
  RandomSpawn: true                   # 参与定时随机生成，默认 false
  ConstantSpawn: false                # 参与已探索区块的补充生成，默认 false
  Conditions:                         # 同级条件全部满足才可生成，省略则没有附加限制
    Humidity: { Min: 8 }               # 原始地形湿度，Min 包含下限
    Temperature: { Max: 8 }            # 原始地形温度，Max 包含上限
    ShoreDistance: { MinExclusive: 20 } # 距海岸的有符号距离，海侧为负，MinExclusive 排除下限
    Height: { MaxExclusive: 90 }       # 生成点的 Y 坐标，MaxExclusive 排除上限
    AtSurface: true                    # true 要求 Y 达到该列地表高度，false 要求 Y 低于该高度
    SkyLight: { MaxExclusive: 0.1 }    # 当前天空亮度，取值 0 到 1
    CellLight: { Max: 7 }              # 生成点上一格的亮度，取值 0 到 15
    Ground:                            # 匹配生成点下一格
      Blocks: [water, grass, dirt]     # 匹配任一资源 ID，省略则只使用 Leaves
      Leaves: true                     # 额外允许任意 LeavesBlock 子类，默认 false
    Any:                               # 任一分支满足即可，分支中的多个条件仍须全部满足
      - Temperature: { Max: 4 }
      - Humidity: { MinExclusive: 10 }
        CellLight: { Max: 6 }
  Weight: 2.5                         # 正数，决定候选间的相对抽选权重
  Count: [1, 2]                       # 正整数或含两端的随机区间，省略为 1，[1, 1] 也消耗一次随机数

# 分段权重和按水底选种示例
Example Rays:
  Location: Water
  Weights:                            # 按书写顺序使用首个命中的权重，未命中则权重为 0
    - Conditions:                     # 分段条件，字段同规则的 Conditions，省略则直接匹配
        ShoreDistance: { MaxExclusive: 10 }
      Weight: 0.5                     # 此分段的正数权重
    - Weight: 1
  SelectByBottom:                     # 从生成点沿当前地形列向下寻找，生成 1 只
    StartBlock: water                 # 生成点为此方块时开始向下查找
    Blocks: { dirt: Ray_Brown, sand: Ray_Yellow } # 首个匹配的方块资源 ID 对应的实体模板名
    Default: Ray_Brown                # 起点不匹配或未找到匹配方块时使用的实体

# 随机选种示例
Example Cave Bears:
  Location: Cave
  Weight: 1
  Choose: [Bear_Black, Bear_Brown]     # 等概率选择其中一个模板，生成 1 只

# 混合族群示例
Example Herd:
  Weight: 0.05
  Herd:                               # 先生成第一种，再把剩余名额分配给另一种
    Count: [3, 5]                     # 族群总请求数量
    First:
      Entity: Bull_Black              # 第一种实体模板名
      Count: [1, 3]                   # 第一种请求数量，最多为族群总数，省略为 1
    Remainder: Cow_Black               # 使用剩余名额的实体模板名

# 逐项抽选示例
Example Horses:
  Weight: 0.05
  Spawns:                             # 按顺序独立检查各项，可生成多种实体
    - Entity: Horse_Black             # 此项的实体模板名
      Chance: 0.35                    # 概率，大于 0 且不超过 1，省略时直接生成
      Count: 1                        # 此项请求数量，写法同规则的 Count，省略为 1
    - Entity: Horse_Palomino
      Chance: 0.3
      Conditions:                     # 此项先检查条件，再抽取概率，省略则无附加限制
        Temperature: { MinExclusive: 8 }
```

- 每条规则选用 `Weight` 或 `Weights`，并选用 `Entity`、`Choose`、`Herd`、`Spawns` 或 `SelectByBottom` 之一。
- 数值条件至少写一侧边界。同一侧选用包含或排除边界之一。书写两侧时，下限须小于上限，或两端相等且都包含。
- 补充生成的规则写 `ConstantSpawn: true`，夜间限制通过 `SkyLight` 指定。
