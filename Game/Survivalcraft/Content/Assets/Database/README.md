# 数据库资源规范

| 目录 | 用途 |
| --- | --- |
| [Entities](../Entities/README.md) | 实体继承、组件挂载、参数覆盖、掉落和食物权重 |
| [Components](../Components/README.md) | 组件类型、继承和默认参数 |
| [Subsystems](../Subsystems/README.md) | 子系统类型、继承和默认参数 |
| [Projects](../Projects/README.md) | 世界项目及其子系统挂载 |

- 文件名使用 `NNN-English Name.yml`。在同一目录按用途归类，模板名在同类资源内唯一。条目上方的注释用于写中文名称。
- 模板之间按名称引用。`Folder` 是可选的运行时目录，供数据库和模组定位对象。同一个模板移到另一个 YAML 文件时可以沿用原名称。
- `Parameters` 下，普通文本是字符串，未加引号的整数及 `true`、`false` 自动识别。空字符串用 `''`。会被识别为布尔值或整数的文本要加引号。
- 其他类型使用 `!类型名`，例如 `!float 1.5`、`!double 0`、`!Game.CreatureCategory LandOther`。坐标和向量按 X、Y、Z 顺序写数组。四元数按 X、Y、Z、W 排列，颜色按 R、G、B、A 排列。
- 参数组用嵌套映射。`{}` 表示初始化为空的参数组。
- `LegacyIds.txt` 记录旧存档和 `.xdb` 用过的对象标识及旧说明。新增条目的内部标识由加载器按名称生成，资源配置使用名称。内置资源加载完成后再应用 `.xdb`。
