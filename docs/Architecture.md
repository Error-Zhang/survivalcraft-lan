# Survivalcraft API 架构文档

本文档面向新加入项目的开发者和模组开发者（包括 AI Agent），帮助快速理解项目的整体架构和运行机制。

## 1. 项目技术概述

| 项目 | 说明 |
|------|------|
| **编程语言** | C# |
| **目标框架** | .NET 10 |
| **图形 API** | OpenGL ES 3.2（使用 Silk.NET 封装）|
| **窗口库** | 桌面端 GLFW，移动端 SDL |
| **目标平台** | Windows、Linux、Android、iOS、Browser（WebAssembly） |
| **游戏类型** | 3D 体素沙盒，野外生存，支持最多 4 人同屏 |
| **模组支持** | 资源覆盖、ModLoader 钩子、HarmonyX 方法注入、运行 Javascript |

> iOS、Browser 图形 API 为 OpenGL ES 3.0，因为 AOT 几乎不支持模组

## 2. 整体分层架构

项目采用三层架构设计，依赖关系自下而上：

```mermaid
graph TB
    E1["Engine 层"] --> E2["EntitySystem 层"]
    E1 --> S["Survivalcraft 层"]
    E2 --> S
```

### 层级职责

| 层级 | 职责 | 关键内容 |
|------|------|----------|
| **Engine** | 底层引擎服务 | 窗口管理、图形渲染、音频播放、输入处理、媒体解码、序列化 |
| **EntitySystem** | 实体系统框架 | Entity（实体）、Component（组件）、Subsystem（子系统）、模板数据库 |
| **Survivalcraft** | 游戏业务逻辑 | 方块定义、具体管理器/子系统/实体组件实现、UI 界面、模组支持 |

### 联机、服务端与测试

- `Survivalcraft.Multiplayer` 是联机模组。Windows 通过 `PackageInternalMods=true` 显式生成和复制内置模组，普通构建不做这一步。桌面端的随包模组和自行安装的模组共用 `Mods/`；Android 在计算 APK 资源前将随包模组放入 `assets/Mods/`，玩家安装的模组仍位于可写数据目录的 `Mods/`。
- `Survivalcraft.CenterServer` 负责房间登记和中继发现，`Survivalcraft.RelayServer` 负责转发联机流量；两者是独立进程，并不是 Windows 游戏项目的源码目录。
- `Survivalcraft.UnitTests` 不启动游戏，包含联机移动插值回归测试；`Survivalcraft.Test` 启动游戏和服务执行集成测试，`Survivalcraft.TestAutomation` 是协助驱动游戏的模组。运行命令与外部夹具要求见 [Development.md](Development.md#windows-测试)。

## 3. 目录结构速览

```text
仓库根目录/
├── Engine/          # 引擎：Engine/ 共享代码，Engine.<平台>/ 平台项目
├── EntitySystem/    # 实体系统：EntitySystem/ 共享代码，EntitySystem.<平台>/ 平台项目
├── Game/            # 游戏：Survivalcraft/ 共享源码和资源，Survivalcraft.<平台>/ 平台项目
├── Mods/            # 联机、第三方兼容、工业时代 2 模组
├── Servers/         # CenterServer、RelayServer 独立服务
├── tests/               # 集成测试、游戏内测试驱动、单元测试
├── build/               # 共享 MSBuild .props 和 .targets
├── scripts/             # 发布和打包命令（从仓库根目录运行）
├── docs/                # 架构和开发文档
└── SurvivalcraftApi.sln # 解决方案入口
```

共享的引擎代码位于 [`Engine/Engine/`](../Engine/Engine/)，按图形、输入、音频等模块组织。实体系统位于 [`EntitySystem/EntitySystem/`](../EntitySystem/EntitySystem/)，主要包含 `GameEntitySystem/` 和 `TemplatesDatabase/`。

解决方案仍按平台组织各平台项目，方便在 IDE 中卸载不需要的平台。命令行构建使用仓库根目录作为起点，参见 [开发文档](Development.md)。

游戏本体 [`Game/Survivalcraft/`](../Game/Survivalcraft/) 的主要目录：

```text
├── Content/
│   ├── Assets/               # 音频、模型、贴图、字体和着色器
│   │   ├── Atlases/          # 精灵图集与坐标表
│   │   └── Textures/Blocks/  # 方块贴图源图
│   └── Config/               # 游戏数据、界面布局和语言
│       ├── Animations/       # 动画模板、参数与播放规则
│       ├── Blocks/           # 方块属性、配方和掉落
│       ├── Clothes/          # 衣物定义与显示顺序
│       ├── Entities/         # 实体模板和组件参数
│       ├── Components/       # 组件模板
│       ├── Subsystems/       # 子系统模板
│       ├── Worlds/           # 项目模板、新世界设置和起始装备
│       ├── UI/               # 对话框、页面、样式和控件
│       └── NewWorldNames.txt # 新世界名称列表
│
├── Animation/               # 3D 模型动画帮助类和内置驱动
├── Block/                   # 方块基类、能力接口和按用途归类的实现
├── Component/               # 实体组件，含 Behavior/、Models/、Player/ 等
├── ContentProvider/         # 内容提供器
├── Dialog/                  # 通用对话框及 BlockEditing/、World/、Community/ 等专题对话框
├── ElectricElement/         # 电路元件，含 Logic/、Inputs/、Lighting/ 等
├── Game/
│   ├── Program.cs           # 程序入口
│   ├── Blocks/              # 方块定义加载、注册和几何生成
│   ├── Cameras/             # 相机基类和不同视角实现
│   ├── Terrain/             # 地形区块、生成、渲染和存储
│   ├── Particles/           # 粒子系统和特效
│   └── Worlds/              # 世界设置、预设和运行模式
├── IContentReader/          # 按音频、模型、图形等资源类型组织的读取器
├── Managers/                # 管理器，含 Blocks/、Content/、Rendering/、Worlds/ 等
├── ModsManager/             # 模组加载、脚本、设置及社区支持
├── Screen/                  # 全屏界面，含 Loading/、Worlds/、Settings/ 等
├── Subsystem/               # 子系统，含 BlockBehavior/、Entities/、Rendering/ 等
└── Widget/                  # 界面控件，含 Controls/、Layout/、Inventory/ 等
```

## 4. 游戏启动流程

```mermaid
sequenceDiagram
    participant P as Program.cs
    participant W as Window.cs
    participant L as LoadingScreen
    participant MM as ModsManager
    participant MS as MainMenuScreen

    P->>W: Main() → EntryPoint()
    P->>P: 注册 Frame/Deactivated 等窗口事件
    W->>W: Window.Run() 创建窗口
    W->>W: LoadHandler() 初始化引擎，触发 Created 事件
    W->>P: Frame 事件 (FrameIndex == 0)
    P->>P: Initialize() 游戏初始化
    P->>L: 显示加载界面
    L->>MM: ModsManager.Initialize()
    L->>MM: 加载模组、合并资源
    L->>L: 初始化方块表、数据库、合成表等数据
    L->>MS: 游戏加载完成，显示主界面
    loop 游戏主循环
        W->>P: Frame 事件
        P->>P: Run() → ScreensManager.Update/Draw
    end
```

### 关键步骤说明

1. **程序入口** [Program.cs](../Game/Survivalcraft/Game/Program.cs)
   - `Main()` 方法处理命令行参数（Windows 端）
   - 调用 `EntryPoint()` 进入游戏初始化

2. **窗口创建** [Window.cs](../Engine/Engine/Engine/Window.cs)
   - 使用 Silk.NET 创建跨平台窗口，初始化 OpenGL ES 上下文
   - 触发窗口 `Load` 事件，调用 `LoadHandler()` 进行引擎初始化和注册窗口事件
   - 触发窗口 `Render` 事件，首帧时开始游戏初始化

3. **游戏初始化** `Program.Initialize()`
   - 初始化 `SettingsManager`、`ScreensManager` 等管理器
   - 进入 `LoadingScreen`

4. **内容加载** [LoadingScreen](../Game/Survivalcraft/Screen/Loading/LoadingScreen.cs)
   - 加载模组列表并排序
   - 合并资源，完成后正式开始渲染游戏画面
   - 合并方块表、数据库、合成表等数据
   - 初始化 `BlockRegistry`、`DatabaseManager` 等管理器

5. **主循环** `Program.Run()`
   - 每帧调用 `ScreensManager.Update()` 和 `ScreensManager.Draw()`

## 5. 核心运行机制：ECS

游戏采用 ECS（Entity-Component-Subsystem）架构，但与典型 ECS 有所不同：

### 核心概念

| 概念 | 说明 | 实例获取方式 | 示例 |
|------|------|--------------|------|
| **Project** | 游戏世界的运行时实例 | `GameManager.Project` | / |
| **Entity** | 游戏实体，是 Component 的容器 | `Project.Entities` | 玩家、动物、箱子 |
| **Component** | 实体的行为和数据组件 | `Entity.FindComponent<T>()` | ComponentHealth、ComponentBody |
| **Subsystem** | 全局的子系统，管理某类功能，每个子系统只有一个实例 | `Project.FindSubsystem<T>()` | SubsystemTerrain、SubsystemTime |

### 数据驱动设计

内置实体、组件、子系统和项目模板由 YAML 加载。模板之间使用稳定 ID 引用。常规方块由 YAML 选择共享实现，专用方块、组件和子系统的 C# 类通过特性绑定相应 ID。启动时校验引用与绑定，再构造运行时数据库。世界存档和联机项目数据通过名称引用模板。[模板规则](../Game/Survivalcraft/Content/Config/README.md#模板规则)

构建时从 C# 特性生成内置资源绑定表和实例工厂，并报告无效、缺失的子系统绑定或重复的 ID。启动资源校验检查生成的绑定是否能与 YAML 对应。带资源绑定的内置方块、组件和子系统由生成的工厂创建。外部模组类型通过原有的反射入口加载。

本体和模组的方块定义共用注册表。方块配置、行为、能力接口与版本迁移的约定见 [方块开发规范](BlockDevelopment.md)。

玩家交互由 `InteractionRaycaster` 查询目标。`PlayerBlockInteraction` 按优先级分派本地动作。联机玩家的选槽、挖掘、瞄准、交互、近战、进食、蓄力和丢弃请求进入同一队列，由 `ReplicatedPlayerActions` 按收到的顺序处理。进食和铁锤蓄力由玩家模板挂载的组件执行，服务端接受请求后才向其他玩家广播结果。`PendingMinerActions` 保存等待动画或回调的目标。`MinerBlockActions` 和 `MinerMeleeActions` 执行世界操作。

渲染、路径、实体生成、电路、植物和方块掉落都通过所属世界的 `BlockRegistrySnapshot` 解析方块索引。掉落表生成经验物品时使用当前世界的经验方块索引。

配方加载先汇总 YAML、动态配方提供器和模组钩子的结果，再按方块注册表发布配方目录。合成台和熔炉使用所属世界的目录，配方手册使用最近发布的目录。模组通过初始化钩子配置配方。若运行期间在游戏线程修改 `CraftingRecipesManager.Recipes`，调用 `PublishRecipes()` 发布修改。合成匹配返回独立的配方副本。

游戏启动层负责接入进程级内容、设置和模板数据库。世界通过 `SubsystemBlocksManager` 拥有方块注册表快照。玩家交互、方块行为、射弹、地形生成、光照和网格构建通过 `GameRuntimeServices` 读取所属世界的方块表。常规地形生成器在 `OnTerrainBrushesCreated` 钩子执行后保留本世界的笔刷集合。新增核心逻辑从调用方或世界读取依赖，界面负责选择操作并提交输入。

`./build/Check-GameDependencies.ps1` 统计核心目录中对全局管理器的直接引用。Windows CI 检查各目录的计数，迁移现有调用后可下调对应基线。脚本按源码文本匹配，类型别名和间接依赖需要在代码审查中检查。

内部实现可按职责使用分层命名空间，例如 `Game.Gameplay` 中的玩家交互和射线查询。公开给模组使用的类型保留完整类型名。移动内部类型前检查 YAML、存档和反射入口中的类型名引用。

**加载流程**：
1. `DatabaseManager` 在模组配置完成后校验依赖并发布模板默认值。读档与创建实体时复制模板参数，再应用各自的覆盖值。
2. `Project` 创建和初始化挂载的子系统与实体，根据实际挂载项检查缺失依赖和依赖环。
3. `Project` 调用 `BindDependencies()`，按依赖顺序加载子系统状态，然后加载实体状态。
4. `Project` 调用 `OnProjectReady()`，再通知现有的项目加载钩子。`SubsystemUpdate` 逐帧调度 `IUpdateable` 实例。

## 6. 跨平台策略

### 共享代码 + 平台项目

```
Engine/Engine/              # 99% 共享代码
Engine/Engine.Android/      # Android 专属
Engine/Engine.Browser/      # 浏览器 专属
……
```

### 条件编译

使用 `#if` 预处理指令处理平台差异，像这样：

```cs
#if ANDROID
using Android.Views;
#elif BROWSER
using Engine.Browser;
#elif WINDOWS
using NativeFileDialogCore;
#endif

#if WINDOWS
    // 仅 Windows 平台执行的代码
#endif
```

**常用编译符号**：

| 符号 | 平台 |
|------|------|
| `ANDROID` | Android 系统 |
| `BROWSER` | 全平台的浏览器（仅 Chrome），不支持模组 |
| `WINDOWS` | Windows 桌面系统 |
| `LINUX` | Linux 桌面系统 |
| `IOS` | iOS/iPadOS 系统，不支持模组中的程序集（`.dll`） |
| `MOBILE` | 等价于 `ANDROID \|\| IOS` |

Windows 端内置了基于 [ANGLE](https://github.com/google/angle) 的兼容模式：启动时若显卡驱动不支持 `OpenGL ES`（原生上下文创建失败），会自动回退到随游戏分发的 `libEGL.dll`/`libGLESv2.dll`（ANGLE，GL-on-D3D）渲染，并在游戏目录写入 `UsingAngle` 标记文件，下次启动直接使用 ANGLE；删除该文件即可重置为自动检测。注意：ANGLE 模式下 GL 上下文来自 EGL 而非 WGL，依赖 `wglGetCurrentContext` 的 VR（OpenXR）功能不可用

## 7. 资源管线

打包器将 `Content/Assets/` 和 `Content/Config/` 的运行时文件映射到 `Content.zip/Assets/`。包图标和元数据位于归档根目录。方块源图和图集配置在构建时生成 `Assets/Textures/Blocks/` 下的图集与布局。

游戏将 `Content.zip/Assets/` 和模组包的 `Assets/` 合并到 `ContentManager.Resources` 中，相同路径按加载顺序覆盖。
游戏运行时，通过 `ContentManager.Get<T>(string name)` 方法来获取转换为指定类型的资源，大致流程如下

```mermaid
flowchart TD
    A["调用 Get<T>(string name)"]
    A --> B{从 Caches<br/>获取缓存}

    B -- 找到 --> Z[返回缓存]

    B -- 未找到 --> C{根据 T 获取<br/>IContentReader}

    C -- 未找到 --> Y[返回 null]

    C -- 找到 --> D[遍历 reader.DefaultSuffix]
    D --> E[从 ContentManager<br/>.Resources 获取<br/>ContentInfo]
    E --> F{还有后缀?}

    F -- 是 --> D
    F -- 否 --> G["调用 reader<br/>.Get(contentInfos)"]
    
    G --> H[使用 Engine.Media<br/>将资源解码/反序列化]
    H --> I[将结果加入缓存]
    I --> J[返回结果]
```

> `DefaultSuffix` 中越靠前的后缀，读取优先级越高  
> 该方法还有带后缀支持的重载，如果手动指定了后缀，将无视读取器的 `DefaultSuffix`  
> 大部分读取器只读取列表中第一个文件，部分读取器需要同时输入两个文件  

## 8. 模组系统

### 模组加载流程

```mermaid
sequenceDiagram
    participant L as LoadingScreen
    participant MM as ModsManager
    participant ME as ModEntity

    L->>MM: Initialize()
    MM->>ME: 扫描 Mods/ 目录中的 .scmod 文件
    ME->>ME: 解析 modinfo.json
    MM->>MM: 按依赖关系等排序模组列表
    
    loop 每个启用的模组
        ME->>ME: CombineContent() 合并资源
        ME->>ME: HandleAssembly() 处理程序集（.dll）
        ME->>ME: 反射查找 ModLoader 子类并初始化
        ME->>ME: 加载启用模组的资源
    end
```

### 游戏数据

| 数据 | 来源 |
| --- | --- |
| 方块及其配方 | `Blocks/*.yml`，条目归类和排序可在 Catalog 配置，分类顺序见 `000-Display.yml` |
| 衣物 | `Clothes/*.yml` |
| 实体和项目模板 | `Entities/`、`Components/`、`Subsystems/`、`Worlds/030-Projects.yml` 中的 YAML |
| 语言字符串 | `Lang/*.json`，模组可追加字符串或覆盖同路径字符串 |

联机模组通过 `ModLoader.ConfigureDatabase` 注册自己的子系统。内置方块字段见 [方块资源 README](../Game/Survivalcraft/Content/Config/Blocks/README.md)。

### ModLoader 钩子系统

模组通过继承 [ModLoader](../Game/Survivalcraft/ModsManager/ModLoader.cs) 类并重写方法来介入游戏逻辑：

```cs
public class TemplateModLoader : ModLoader {
    public override void __ModInitialize() {
        ModsManager.RegisterHook("OnLoadingFinished", this, 1);
    }

    // 必须在 __ModInitialize() 方法中注册，否则无效
    public override void OnLoadingFinished(List<Action> actions) {
        Log.Information("Survivalcraft Template Mod: Game Loaded. 来自生存战争示例模组：游戏已加载。");
    }
}
```

**钩子执行顺序**：
- 默认按模组加载顺序依次执行
- 使用 `RegisterHook(name, loader, priority)` 手动设置钩子的执行优先级
- 部分方法返回 `true` 可阻断后续模组执行

### HarmonyX 方法注入

详见 HarmonyX [官方文档](https://github.com/BepInEx/HarmonyX/wiki)

你可以在 `ModLoader.__ModInitialize()` 运行 `PatchAll()` 方法

```cs
public class TemplateModLoader : ModLoader {
    public override void __ModInitialize() {
        Harmony harmony = new Harmony("xfdz.SurvivalcraftTemplateMod");
        harmony.PatchAll();
    }
}
```

### 示例模组项目

[点此打开](https://atomgit.com/SC-SPM/SurvivalcraftTemplateModForAPI)

## 9. 关键管理器速查

> 位置：[Survivalcraft/Managers](../Game/Survivalcraft/Managers/)；`ModsManager` 单独位于 [Survivalcraft/ModsManager](../Game/Survivalcraft/ModsManager/)

| 管理器 | 职责 |
|--------|------|
| `ModsManager` | 模组加载、数据合并、Hook 分发 |
| `ScreensManager` | 界面切换、全屏界面管理 |
| `DialogsManager` | 对话框显示/隐藏 |
| `BlockRegistry` | 方块注册与查询 |
| `DatabaseManager` | 实体/子系统模板数据库 |
| `CraftingRecipesManager` | 合成表管理 |
| `SettingsManager` | 游戏设置持久化 |
| `ContentManager` | 资源加载、资源获取 |
| `WorldsManager` | 加载存档列表，新建、导入、导出存档 |
| `GameManager` | 打开、运行、保存存档 |

## 10. 专项技术文档

* [生物模型系统](CreatureModelSystem.md) - 生物 3D 模型的骨骼、网格、动画、渲染
* [地形系统](TerrainSystem.md) - 地形的数据结构、更新、生成、渲染、序列化、主动变更
* [UI 界面系统](UiSystem.md) - 游戏 UI 界面的管理器、布局流程、主要容器组件、使用示例
