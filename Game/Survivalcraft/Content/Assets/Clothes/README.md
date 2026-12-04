# 衣物和护甲

此目录定义衣物的装备属性、贴图和展示顺序。衣物成品及配方使用 `Blocks/080-Clothes.yml` 中的 `clothing` 方块。

| 文件 | 用途 |
| --- | --- |
| `000-Display.yml` | 配置分类和展示顺序 |
| `010-Base.yml` | 同类衣物共用的属性 |
| `020-Cloth.yml` | 旧衣物和棉布衣物 |
| `030-Leather and Fur.yml` | 皮革和毛皮衣物 |
| `040-Armor.yml` | 木甲、锁子甲和金属等护甲 |

- 文件名使用 `NNN-English Name.yml`。定义使用全目录唯一的英文 ID，每条定义上方只写中文名称。
- `Index` 是存档、联机数据、合成配方和模组补丁使用的数字 ID。现有编号保持固定，新衣物分配空闲编号。
- 每件衣物在 `000-Display.yml` 中登记一次。分类按书写顺序展示。每个系列的首项用 `10`、`20`、`30` 等整数标记，其余用 `_` 按书写顺序显示。
- 属性按条目、继承的基础配置、加载器默认值依次取用。共享配置直接填写可继承的属性。每件衣物最多选一个共享配置。

```yaml
# 000-Display.yml
Display:                              # 分类和衣物顺序
  # 衣物
  Clothing:                           # 英文分类名
    # 旧衣物
    old_hat: 10                       # 小类第一项
    old_tank_top: _                   # 在小类中按书写顺序展示

# 010-Base.yml
Profiles:                             # 共享配置
  # 布料衣物
  cloth:                              # 英文配置 ID，下方可使用衣物属性
    ArmorProtection: 0.1
    Sturdiness: 25
    CanBeDyed: true

# 020-Cloth.yml
# 旧帽子
old_hat:                              # 衣物 ID，与 Display 中的条目一致
  Index: 32                           # 唯一数字 ID，范围 0 到 1023，必填
  Inherit: cloth                      # 选填，引用 Profiles 中的配置 ID
  DisplayName: '[ClothingBlock:32]'   # 名称或翻译引用，默认按 Index 查找名称
  Description: '[ClothingBlock:32]'   # 描述或翻译引用，默认按 Index 查找描述
  Slot: Head                          # 装备部位，填 Head、Torso、Legs、Feet 或已注册的模组部位
  ArmorProtection: 0.1                # 防护系数，非负，默认 0
  Sturdiness: 25                      # 耐用度和吸收伤害的计算参数，必填正数
  Insulation: 4                       # 保暖值，非负，默认 0
  MovementSpeedFactor: 1              # 徒步移动倍率，正数，默认 1
  SteedMovementSpeedFactor: 1         # 坐骑移动倍率，正数，默认 1
  DensityModifier: 0                  # 穿着后增加的密度，可为负，默认 0
  IsOuter: true                       # 使用外层衣物模型，默认 false
  CanBeDyed: true                      # 允许染色，默认 false
  Layer: 1                             # 同部位穿戴层级，非负整数，默认 1
  PlayerLevelRequired: 1              # 穿戴所需等级，正整数，默认 1
  TextureName: Textures/Clothing/OldHat # 必填，贴图路径省略扩展名
  UseLazyLoading: false               # true 时首次使用才加载贴图，默认 false
  ImpactSoundsFolder: Audio/Impacts/Soft # 受击音效目录，默认空
```

模组 `.clo` 文件在本体数据加载后合并，使用 `Index` 定位条目，`New-` 修改属性，`Remove` 删除条目。提供整个 `Assets/Clothes.xml` 的模组也可以替换内置衣物表。
