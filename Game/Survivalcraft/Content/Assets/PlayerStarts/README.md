# 玩家初始装备

`010-Loadouts.yml` 定义玩家首次出生时穿的衣物和物品栏里的物品。联机时由主机应用配置。重生时各套装部位为空，配置的物品数量为零。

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
