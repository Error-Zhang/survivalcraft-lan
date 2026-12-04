# 游戏配置

## 目录和文件

| 路径 | 用途 |
| --- | --- |
| [Blocks](Blocks/README.md) | 方块属性、分类排序、配方、掉落和贴图动画 |
| [Clothes](Clothes/README.md) | 衣物属性、共享参数和显示顺序 |
| [Entities](Entities/README.md) | 实体继承、组件参数、掉落和食物权重 |
| [Components](Components/README.md) | 组件类型、继承和默认参数 |
| [Subsystems](Subsystems/README.md) | 子系统类型、继承和默认参数 |
| [Projects](Projects/README.md) | 世界项目模板及其启用的子系统 |
| [CreatureSpawns](CreatureSpawns/README.md) | 生物的生成条件与数量 |
| [PlayerStarts](PlayerStarts/README.md) | 玩家初始物品和装备 |
| [Worlds](Worlds/README.md) | 新世界的默认设置和调色板 |
| [Animations](Animations/) 和 [AnimationTemplates](AnimationTemplates/) | 生物动画配置和共享模板，字段见 [动画配置参考](../../../../docs/AnimationConfigReference.md) |
| [Dialogs](Dialogs/)、[Screens](Screens/)、[Styles](Styles/) 和 [Widgets](Widgets/) | UI 布局、样式和可复用控件，写法见 [UI 系统](../../../../docs/UiSystem.md) |
| [Lang](Lang/) | 按语言维护的游戏文本 |
| [NewWorldNames.txt](NewWorldNames.txt) | 新世界的随机名称列表 |
| [modinfo.json](modinfo.json) 和 [modinfo-scheme.json](modinfo-scheme.json) | 内置资源包信息和字段校验规则 |

## 模板规则

- 文件名使用 `NNN-English Name.yml`。模板名在同类资源内唯一，条目上方用中文名称作注释。
- 模板之间按名称引用。同一个模板移到另一个 YAML 文件时沿用原名称。
- `Class` 指定实际运行的 C# 类。组件和子系统的默认参数直接写在条目下。`Inherit` 可指定父模板，组件默认继承 `Component`，子系统默认继承 `Subsystem`。
- 在组件和子系统模板里，`10` 是整数，`10.0` 是单精度浮点数，`true` 和 `false` 是布尔值。数字或布尔值作为文本时加引号，空字符串写 `''`。
- `[1, 2]` 和 `[1, 2, 3]` 分别是二维和三维向量。其他类型用 `!类型名`，例如 `!double 0`、`!Point2 [0, 0]`、`!Point3 [0, 0, 0]`、`!Quaternion [0, 0, 0, 1]`、`!Color [255, 255, 255, 255]` 或 `!Game.CreatureCategory LandOther`。向量、坐标和四元数按轴顺序填写，颜色按 R、G、B、A 排列。
- 实体覆盖参数时使用组件已定义的类型。例如模板写 `Mass: 10.0`，奶牛可以直接写 `Mass: 350`。
- 参数组用嵌套映射。`{}` 表示空的参数组。
- 世界存档和联机项目数据通过模板名称引用实体和项目。模板用于创建新实例，存档负责记录实例状态。
