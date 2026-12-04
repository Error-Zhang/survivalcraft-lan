# 资源规则

## 通用

- 同类条目放在同一个 YAML 文件。目录和文件名声明分组与顺序，YAML 声明属性，C# 提供默认值和运行逻辑。
- 每个条目使用稳定键。移动条目或修改显示名时保留原键。
- 按用途分组字段。每个文件的第一条列全字段并写中文注释，其余条目只写需要覆盖的属性。
- 迁移格式后对比新旧运行时数据和顺序。旧格式由各自的兼容入口读取。

## 方块

- 文件名使用 `三位数字-分类名.yml`。数字决定排序，分类名保留大小写和空格，如 `010-Terrain.yml`、`110-Spawner Eggs.yml`。
- 默认分类只写在文件名中。移动条目即可换分类。由变体提供的分类用 `{}` 占位。
- 条目键使用全局唯一的小写下划线名称，条目上方写中文名。`ClassName` 填已注册的 C# 类名，其余属性名使用 C# 字段名。
- 省略字段或填空字符串时，使用方块类的默认值。三维向量写成 `[X, Y, Z]`。
- 方块引用加引号。`'#'` 引用当前方块，`'#DirtBlock'` 引用指定 C# 类。
- `Appearance` 下的贴图字段按 [方块贴图规则](../../../BlockTextures/README.md) 填写。

## 掉落

- 掉落写在 `Mining.Drops`。`Items` 每项用 `Block` 指定方块资源 ID，`self` 引用当前方块。`Items: []` 表示无物品掉落。
- `Count` 默认为 1，可写固定数量或两端都包含的整数范围 `[最少, 最多]`。小数表示整数部分加一次按小数部分判定的额外掉落。`Experience` 默认为 0，也可写小数。
- 互斥分支写在 `Alternatives`，各分支可填写 `Items`、`Experience` 和 `Debris`。前面的分支各写绝对概率 `Chance`，概率之和小于 1，最后一项省略 `Chance` 作为兜底。
- 状态由方块类计算。掉落项的 `Data` 可指定固定状态，省略时使用方块类计算的状态或 0。工具门槛沿用 `Mining.RequiredToolLevel` 和方块类现有的条件判断。
- `Debris` 控制破坏碎屑，省略时沿用方块类的默认行为。

## 蛋类型

- `EggTypes` 只写在 `EggBlock` 条目下。每项的 `Id` 对应方块数据中的蛋类型位。
- `Creature` 填实体模板名称。 `DisplayName` 支持数据库语言资源占位符，例如 `[DisplayName:84]`。
- `Texture` 填图集中的贴图 ID。`Color` 按 `[R, G, B, A]` 填写，`ScaleUV` 按 `[X, Y]` 填写。
- `ShowEgg`、`NutritionalValue`、`SwapUV` 和 `Scale` 由蛋方块、产蛋行为和图鉴共同读取。

## 配方

- 配方写在产物方块的 `Recipes` 下。配方键使用小写下划线名称，在全部内置方块中唯一。
- 产物类取自方块的 `ClassName`。按需填写 `ResultData`、`ResultCount`、`RequiredHeatLevel` 和 `RequiredPlayerLevel`。
- `Ingredients` 每行最多三格，共一到三行。填 `CraftingId` 或带数据值的原料名，空格写 `null`。
- 产量和玩家等级默认 1，热量默认 0，描述默认 `'[0]'`。返还物用 `Remains` 和 `RemainsCount`。
- `Legacy.Order` 使用 `三位数字-旧分组/三位数字` 保留旧配方顺序。`Symbols`、`UnusedIngredients` 和 `TrailingSpaces` 还原旧配方图案，供 `.cr` 补丁匹配。新增配方省略 `Legacy`。
