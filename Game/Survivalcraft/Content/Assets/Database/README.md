# 数据库资源规范

| 目录 | 用途 |
| --- | --- |
| [Entities](../Entities/README.md) | 实体继承、组件及其参数、掉落和食物权重 |
| [Components](../Components/README.md) | 组件类型、继承和默认参数 |
| [Subsystems](../Subsystems/README.md) | 子系统类型、继承和默认参数 |
| [Projects](../Projects/README.md) | 世界项目及启用的子系统 |

- 文件名使用 `NNN-English Name.yml`。模板名在同类资源内唯一，条目上方用中文名称作注释。
- 模板之间按名称引用。同一个模板移到另一个 YAML 文件时沿用原名称。
- `Class` 指定实际运行的 C# 类。组件和子系统的默认参数直接写在条目下。`Inherit` 可指定父模板，组件默认继承 `Component`，子系统默认继承 `Subsystem`。
- 在组件和子系统模板里，`10` 是整数，`10.0` 是单精度浮点数，`true` 和 `false` 是布尔值。数字或布尔值作为文本时加引号，空字符串写 `''`。
- `[1, 2]` 和 `[1, 2, 3]` 分别是二维和三维向量。其他类型用 `!类型名`，例如 `!double 0`、`!Point2 [0, 0]`、`!Point3 [0, 0, 0]`、`!Quaternion [0, 0, 0, 1]`、`!Color [255, 255, 255, 255]` 或 `!Game.CreatureCategory LandOther`。向量、坐标和四元数按轴顺序填写，颜色按 R、G、B、A 排列。
- 实体覆盖参数时使用组件已定义的类型。例如模板写 `Mass: 10.0`，奶牛可以直接写 `Mass: 350`。
- 参数组用嵌套映射。`{}` 表示空的参数组。
- `LegacyIds.txt` 保存旧存档和 `.xdb` 用过的对象标识、目录及旧说明。新增条目的内部标识由加载器按名称生成。内置资源加载后再应用 `.xdb`。
