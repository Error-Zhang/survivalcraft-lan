# 实体资源规则

- 文件名使用 `三位数字-分类名.yml`。数字决定加载顺序，分类名对应文件内容。
- 文件按资源用途分组，实体模板名是全局唯一键。
- `Loot` 和 `LootOnFire` 使用序列。每项必须填写 `Block`，数量字段使用 `MinCount`、`MaxCount`，概率字段使用 `Probability`。
- `Block` 填方块资源 ID，`Data` 省略时为 0。空序列表示明确没有掉落。
- `FoodFactors` 使用 `FoodType` 枚举名作为键，省略的类型为 0。空映射表示明确没有可食用类型。
- 新实体资源优先于 `Database.xml`，未迁移实体继续读取旧组件参数。
