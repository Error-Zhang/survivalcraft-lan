# 游戏配置

## 目录和文件

| 路径 | 用途 |
| --- | --- |
| [Blocks](Blocks/README.md) | 方块属性、分类排序、配方、掉落和贴图动画 |
| [Clothes](Clothes/README.md) | 衣物属性、共享参数和显示顺序 |
| [Entities](Entities/README.md) | 实体继承、组件参数、掉落和食物权重 |
| [Components](Components/README.md) | 组件类型、继承和默认参数 |
| [Subsystems](Subsystems/README.md) | 子系统类型、继承和默认参数 |
| [CreatureSpawns](CreatureSpawns/README.md) | 生物的生成条件与数量 |
| [Worlds](Worlds/README.md) | 项目模板、默认设置、调色板和玩家初始装备 |
| [Animations](Animations/README.md) | 生物动画配置和共享模板 |
| [UI](UI/) | 对话框、页面、样式和可复用控件，写法见 [UI 系统](../../../../docs/UiSystem.md) |
| [Lang](Lang/) | 按语言维护的游戏文本 |
| [NewWorldNames.txt](NewWorldNames.txt) | 新世界的随机名称列表 |
| [modinfo.json](modinfo.json) 和 [modinfo-scheme.json](modinfo-scheme.json) | 内置资源包信息和字段校验规则 |

## 跨文件引用

- 跨文件引用填写目标定义的 ID，例如起始装备引用衣物 ID，掉落和返还物引用方块 ID。
- 内置类用 `[BlockId("dirt")]`、`[ComponentTemplate("Body")]` 或 `[SubsystemTemplate("Players")]` 声明 ID。YAML 用同一 ID 定义参数，C# 类可直接改名。
- 项目通过 `Subsystems` 列表挂载模板。实体通过 `Components` 列表挂载组件，有参数时在组件名下展开。挂载名与模板名不同时显式填写对应关系。
- 加载时校验重复 ID、缺失的定义或特性、抽象模板挂载和项目子系统依赖。新增子系统默认要求在 `GameProject` 挂载，可选子系统用 `OptionalMount = true` 标记。
- 配方产物取自所属方块。单实体生成规则省略 `Entity` 时取规则 ID。
- 衣物按定义文件及条目的书写顺序展示。方块和实体的独立分类与排序在各自的 `000-Display.yml` 中配置。

## 模板规则

- 文件名使用 `NNN-English Name.yml`。模板名在同类资源内唯一，条目上方用中文名称作注释。
- 模板之间按名称引用。同一个模板移到另一个 YAML 文件时沿用原名称。
- 组件和子系统的默认参数直接写在条目下。只用于继承的模板写 `Abstract: true`。`Inherit` 可指定父模板，组件默认继承 `Component`，子系统的默认规则见 [Subsystems](Subsystems/README.md)。
- 在组件和子系统模板里，`10` 是整数，`10.0` 是单精度浮点数，`true` 和 `false` 是布尔值。数字或布尔值作为文本时加引号，空字符串写 `''`。
- `[1, 2]` 和 `[1, 2, 3]` 分别是二维和三维向量。其他类型用 `!类型名`，例如 `!double 0`、`!Point2 [0, 0]`、`!Point3 [0, 0, 0]`、`!Quaternion [0, 0, 0, 1]`、`!Color [255, 255, 255, 255]` 或 `!Game.CreatureCategory LandOther`。向量、坐标和四元数按轴顺序填写，颜色按 R、G、B、A 排列。
- 实体只覆盖组件模板或其父模板已声明的字段。覆盖值沿用模板中的类型，例如模板写 `Mass: 10.0`，实体可写 `Mass: 350`。新增参数先在组件模板里声明默认值。
- 参数组用嵌套映射。`{}` 表示空的参数组。
- 世界存档和联机项目数据通过模板名称引用实体和项目。模板用于创建新实例，存档负责记录实例状态。

## 发布包校验

`dotnet build Game/Survivalcraft.Windows/Survivalcraft.Windows.csproj -c Release -t:ValidateResources` 构建并校验输出目录里的 `Content.zip`。Windows CI 使用同一命令。维护用 README 留在源码目录。
