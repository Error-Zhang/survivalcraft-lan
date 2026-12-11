# Survivalcraft API 架构文档

本文档面向新加入项目的开发者和模组开发者（包括 AI Agent），帮助快速理解项目的整体架构和运行机制。

具体编码、配置、测试和提交要求见 [开发标准](DevelopmentStandards.md)。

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

箭头从被依赖层指向使用它的模块。

```mermaid
graph TB
    M["Engine.Mathematics"] --> V["Engine.Voxels"]
    M --> C["Engine.Core"]
    M --> SIM["Survivalcraft.Simulation"]
    M --> MC["Survivalcraft.Mods.Contracts"]
    C --> E["Engine 共享运行时"]
    C --> ES["EntitySystem"]
    E --> PA["Platforms 引擎适配"]
    E --> S["Survivalcraft"]
    PA --> PH["Platforms 游戏宿主"]
    S --> PH
    V --> S
    ES --> S
    SIM --> S
    MC --> S
    N["Survivalcraft.Transport"] --> S
    N --> NL["Survivalcraft.Transport.LiteNetLib"]
    NL --> S
    NL --> R["Survivalcraft.RelayServer"]
    N --> R["Survivalcraft.RelayServer"]
    MM["Survivalcraft.Networking.Matchmaking"] --> S
    MM --> CS["Survivalcraft.CenterServer"]
    S --> DS["Survivalcraft.DedicatedServer"]
    N --> WG["Survivalcraft.WebTransportGateway"]
    NL --> WG
```

### 层级职责

| 层级 | 职责 | 关键内容 |
|------|------|----------|
| **Engine.Mathematics** | 共用数学类型 | 坐标、向量、变换、包围盒和射线 |
| **Engine.Core** | 无平台基础服务 | 集合、A* 搜索、固定步长时钟、帧时钟、主线程调度、无头帧宿主、窗口尺寸与显示模式契约、运行路径、控制台与网络日志接收器、无窗口宿主日志初始化、媒体流契约、日志接口、序列化、类型发现 |
| **Engine.Voxels** | 体素运行时 | 16×16×16 三维区块、区块列索引、按 XYZ 加载卸载、密度采样、光照传播、网格面生成、射线遍历和区块编码 |
| **Engine** | 共享运行时 | 窗口生命周期、图形渲染、音频播放、输入状态和媒体解码。图形资源和动画注册表由引擎内部维护并通过只读视图提供诊断 |
| **Survivalcraft.Simulation** | 游戏模拟基础 | 游戏模式、玩家统计、世界规则和不可变模拟配置，不依赖窗口、UI 和平台宿主 |
| **Survivalcraft.Mods.Contracts** | 模组契约 | 模组清单、配置描述和无 UI 的配置校验 |
| **Platforms** | 平台适配与应用宿主 | `Engine/` 实现原生窗口、图形和存储能力，`Game/` 负责操作系统入口、应用资源和打包 |
| **EntitySystem** | 实体系统框架 | Entity（实体）、Component（组件）、Subsystem（子系统）、模板数据库 |
| **Survivalcraft.Transport** | 联机传输 | 中继帧、分片、组包和连接索引。LiteNetLib 适配在独立项目中 |
| **Survivalcraft.Networking.Matchmaking** | 房间查询 | 中心服务响应契约、房间码解析和中继候选选择 |
| **Survivalcraft** | 游戏业务逻辑 | 方块定义、具体管理器/子系统/实体组件实现、UI 界面、内置联机与模组支持 |

体素值用 64 位保存，包含 12 位方块编号、4 位光照和 18 位状态，编号 0 表示空气。体素引擎支持配置高度范围，游戏世界使用 Y=0–255。存档和联机快照用 XYZ 区块坐标寻址，列元数据与区块分别保存。数据驻留、联机发送和渲染网格随玩家高度更新，数据范围在网格外保留额外高度用于碰撞和光照。平坦世界按分段生成。完整的标准地形存档只展开正在请求的分段。首次生成标准地形列时，跨高度的自然特征仍集中计算，确认独立的未请求岩层可直接压缩暂存。游戏层提供地形规则、方块材质、交互规则和渲染提交。

`VoxelWorld` 使用三维区块坐标的线性探查索引。槽位状态独立保存，tombstone 支持卸载后的探查链连续性，空值仍表示已经加载的全空气区块。索引按活跃区块数量自动清理墓碑或扩容，避免流送热路径为每次加载和卸载创建哈希节点。

体素运行时程序集名为 `Engine.Voxels`，公开类型按职责放在 `Engine.Voxels.Chunks`、`Generation`、`Meshing`、`Queries`、`Simulation`、`Storage` 和 `World` 子命名空间中。它仅依赖 `.NET 10` 和 `Engine.Mathematics`。从仓库根目录可单独运行它的测试。

```powershell
dotnet test tests/Engine.Voxels.Tests/Engine.Voxels.Tests.csproj -c Release
```

体素模块的目录按职责划分。`Chunks/` 管理体素数据与索引，`World/` 管理世界高度和驻留窗口，`Storage/` 封装区块编码和存储。`Generation/` 接收宿主提供的材料和密度规则，`Queries/` 提供射线遍历，`Simulation/` 提供光照和流体通用操作，`Meshing/` 输出供渲染器使用的方块面。

外部网格生成器和导出器可通过 `GetDenseCells` 借用稠密区块的只读跨度。同质区块返回空跨度和统一值，需要完整数据时用 `CopyCellsTo` 写入自备缓冲区。两种读取方式都要求调用方在读取期间暂停该区块的写入。 [区块数据接口](../Engine/Voxels/Chunks/VoxelChunk.cs)

独立宿主可将 `VoxelSectionStorage.TryLoad` 直接接到 `VoxelWorld.UpdateStreaming`，也可以提供生成器或异步任务的查询回调。回调返回 `false` 时可在后续更新重新查询。返回 `true` 且区块为 `null` 时，世界会登记已加载的全空气区块，首次写入非默认体素值时才分配区块对象。`TryGetChunk` 和 `TryRemoveChunk` 都可用 `true` 与 `null` 表示这种区块。释放回调接收坐标和可空区块，使宿主能保存全空气记录。保存抛出异常时，区块会保留。

宿主可用 `VoxelWorld.AreChunksLoaded(minCell, maxCell)` 确认移动、编辑或查询所需的区块是否全部可用。范围包含两个端点，并按世界高度裁切。空区块完成加载后也满足查询。使用自有区块索引的宿主可以调用 `VoxelWorldHeight.TryGetChunkBounds`，采用相同的坐标换算规则。 [体素世界](../Engine/Voxels/World/VoxelWorld.cs) · [世界高度](../Engine/Voxels/World/VoxelWorldHeight.cs)

### 联机、服务端与测试

- 联机客户端与第三方联网适配直接编入共享游戏程序集 `Survivalcraft.dll`，由平台宿主的游戏引用带入构建与发布。
- `Survivalcraft.CenterServer` 负责房间登记和中继发现，`Survivalcraft.RelayServer` 负责转发联机流量；两者是独立进程，并不是 Windows 游戏项目的源码目录。
- `Survivalcraft.Authoritative.Contracts` 保存专用服务器部署参数和权威会话契约，不依赖 Engine、Game 或 Web 宿主。
- `Survivalcraft.Authoritative` 保存无窗口权威世界上下文和模拟时钟，只依赖 Engine.Core、体素、实体、Simulation 与契约层。`AuthoritativeWorldContext` 持有 `Simulation.WorldConfiguration` 和运行时配置快照，Game 的专用服务器会话只负责把已加载的世界配置接入权威 Tick。
- `ServerAutosaveScheduler` 位于 `Survivalcraft.Authoritative.Contracts`，按会话 Tick 的模拟时间累计自动存档，不读取 Game 的全局墙上时钟。服务端适配层只接收触发结果并执行存档，存档节奏可以在无窗口环境单独测试。部署参数通过 `--autosave-interval` 以秒配置。
- `Survivalcraft.DedicatedServer.Hosting` 只提供进程生命周期、数据目录锁、停止信号、标准输入 stop 命令、无头帧推进和固定步长循环，依赖 `Engine.Core` 与 `Survivalcraft.Authoritative.Contracts`。
- `Game/Survivalcraft/Server` 承载 Game 内部的权威服务器宿主和世界初始化，公开 `DedicatedServerHost` 作为唯一进入点。`Survivalcraft.DedicatedServer.GameAdapter` 只把 `DedicatedServerOptions` 转交给这个宿主，不再通过 friend assembly 访问 Game 内部实现。`Survivalcraft.DedicatedServer` 只负责进程入口、参数和宿主组合。
- `Survivalcraft.DedicatedServer` 通过 `IAuthoritativeServerSession` 将 Game 宿主交给 Hosting 宿主运行。
- 专用服务器发布由 `build/DedicatedServerPublishManifest.json` 声明必需程序集和禁止的客户端依赖，`build/Check-DedicatedServerPublish.ps1` 同时检查发布目录文件和 `.deps.json`。共享 `Survivalcraft.dll`、`Engine.dll` 仍由 GameAdapter 使用，客户端可选程序集不随服务端发布。
- `Survivalcraft.WebTransportGateway` 使用 HTTP/3 WebTransport 接收浏览器可靠流，并把房间控制和游戏分片桥接到 RelayServer。它不持有世界状态。
- DedicatedServer 的启动入口已经拆成平台内容、运行时服务和世界服务三个阶段。无头入口不再进入动画配置和方块表现资源目录，保留物理、碰撞、更新、存档和网络同步。
- 模型格式已按客户端适配器拆分。`Engine.Runtime` 只保留通用模型数据、Collada 和 `ModelImageData`，`Engine.Modeling.Gltf` 单独承载 SharpGLTF、GLTF 转换器和材质扩展。五个客户端入口显式注册 GLTF，DedicatedServer 不引用该程序集。
- 模组配置契约已下沉到 `Survivalcraft.Mods.Contracts`。设置描述先经过无 UI 的结构校验，再由客户端解析为 Widget 编辑器。DedicatedServer 可以复用清单和设置契约，不加载客户端 UI。
- 客户端 Mod UI 的数据驱动设置先解析为 `RuntimeModSettingElement` 快照，再由 `ModSettingsRuntimeState` 建立路径索引和值存储。页面、描述符和公开目录通过只读视图暴露，状态注册和持久化可以在无窗口测试环境中运行。
- Mod UI 页面目录、语言目录、应用配置和禁用状态均通过宿主管理器的只读视图访问，状态变更经过持久化或注册入口发布。
- Mod 目录由 `ModCatalogState` 持有，`ModListAll` 和 `ModList` 对外只提供只读视图。排序、重建、依赖检查和移除通过 `ModsManager` 的显式入口完成。程序集、Hook、ModLoader 和实体名称注册表也使用相同的注册与查询边界。
- 游戏运行时配置通过 `RuntimeConfigurationSnapshot`、`RuntimeConfigurationOverrides` 和 `RuntimeConfigurationStore` 原子发布。配置源先转换为覆盖项，再由 Simulation 层工厂合并已校验的默认值，设置变更通过 `SettingsManager.SettingChanged` 更新，不在热路径重建对象。
- 玩家信息、玩家统计、游戏模式、世界身份、会话、环境和地形规则已下沉到 `Survivalcraft.Simulation`。`WorldConfiguration` 是服务端和客户端共用的规则聚合，`WorldSettings` 只在 Game 层扩展调色板、方块注册和 Mod 钩子。`Survivalcraft.Simulation.Players.PlayerInfo` 只保存跨客户端和服务端共享的玩家数据。该程序集只依赖数学和实体数据层，Game 通过显式引用接入，世界存档只由 Game 适配器负责序列化。
- 模型导入数据的公开集合统一返回 `ReadOnlyCollection` 或 `ReadOnlyDictionary`。Collada 和 GLTF 导入器通过内部 `Mutable*` 视图构建，模型运行时只消费只读数据，避免渲染层或 Mod 直接改写导入结果。
- OGG 和 MP3 解码器由各客户端入口注册，依赖归入 `Engine.Audio.Codecs`。DedicatedServer 的发布目录和依赖清单均可省去该程序集及其解码库。
- 服务端当前仍加载共享的 `Survivalcraft.dll`，源码中的模拟与呈现类型也仍在同一程序集。世界规则、玩家统计、世界时间和季节计算已经下沉到 `Survivalcraft.Simulation`。模型和音频的可选依赖已经从 Engine.Runtime 移出，服务端表现代码仍按实体呈现组件和宿主生命周期继续拆分。
- `Networking/Transport/Discovery/` 提供局域网报文和 UDP 收发。客户端按游戏状态生成房间快照。`Networking/Matchmaking/` 提供中心服务查询契约，由中心服务和客户端共同引用。
- 在 `Game/Survivalcraft/Multiplayer/` 下，`Network/Connections/` 存放局域网和中继会话，`Network/Discovery/` 负责查询和发现，`Network/Protocol/` 存放消息与编解码，`Network/Replication/` 处理游戏状态同步。实体同步包的会话快照和帧收集表由协议实现私有持有，只能通过会话注册和清理入口访问，避免调用方直接修改权威同步状态。游戏挂接代码在 `Integration/`，第三方联网适配在 `ModIntegration/`，联机界面在 `UI/`。
- Game 子系统的更新、绘制、天气、天空、音频、体块、抛射物、玩家管理和实体命名注册表由所属子系统私有持有。对外使用只读视图、计数诊断或明确的添加、移除和查询入口，测试通过无窗口的内部诊断契约验证不变量。
- `Survivalcraft.UnitTests` 不启动游戏，包含联机移动插值回归测试；`Survivalcraft.Test` 启动游戏和服务执行集成测试，`Survivalcraft.TestAutomation` 是协助驱动游戏的模组。运行命令与外部夹具要求见 [Development.md](Development.md#windows-测试)。

## 3. 目录结构速览

```text
仓库根目录/
├── Platforms/       # 五个平台宿主与操作系统接口适配
├── Engine/
│   ├── Foundations/ # Core/ 与 Mathematics/，供无宿主项目引用
│   ├── Voxels/       # 独立体素运行时
│   └── Runtime/      # 窗口生命周期、渲染、输入和音频的共享运行时
├── EntitySystem/    # 实体系统和模板数据库
├── Game/            # 游戏源码与内容资源
├── Networking/      # 共享联机传输项目
├── Mods/            # 独立游戏模组，例如工业时代 2
├── Servers/         # Authoritative.Contracts、DedicatedServer.GameAdapter、DedicatedServer、DedicatedServer.Hosting、CenterServer、RelayServer、WebTransportGateway 独立服务
├── tests/               # 集成测试、游戏内测试驱动、单元测试
├── build/               # 共享 MSBuild .props 和 .targets
├── docs/                # 架构和开发文档
└── SurvivalcraftApi.sln # 解决方案入口
```

每个平台下的 `Engine/` 存放引擎适配，`Game/` 存放应用入口和平台打包配置。共享的原生适配位于 `Platforms/Shared/`。实体系统位于 `EntitySystem/`，包含实体项目和模板数据库，游戏和工具可直接引用同一项目。 [平台宿主](../Platforms/) · [实体系统](../EntitySystem/)

宿主在启动入口显式调用对应平台引擎的 `PlatformBootstrap.Initialize()`，按固定顺序注册窗口、输入、音频、浏览器、剪贴板、文件关联、文件对话框、字体和存储后端。初始化入口幂等，游戏和模组通过引擎入口使用这些能力。自定义存储后端须在第一次文件操作前注册，首次使用时会固定后端，让同一进程的读写始终落在一致的位置。文件系统访问、路径解析和平台识别位于 `Engine.Core`，图形与宿主实现继续由平台程序集提供。`HostLogging` 位于 Engine.Core，只注册无窗口日志接收器。平台窗口初始化随后调用 Engine.Runtime 的 `WindowHostLogging`，把字符串错误反馈接入窗口标题。DedicatedServer 只初始化 `HostLogging`，不会加载窗口标题适配。[核心存储](../Engine/Foundations/Core/Services/Storage.cs) · [核心平台契约](../Engine/Foundations/Core/Platform/)

五个平台的引擎适配器各自生成程序集，并引用同一份共享 `Engine.dll`。共享引擎工程可以独立构建。各平台的游戏启动器引用共享 `Survivalcraft.dll` 和对应的引擎适配器，各自提供入口、资源来源和打包配置。Windows、Linux 与 Android 通过 `Survivalcraft.Scripting` 安装脚本运行时。分层检查核对宿主的程序集名称、项目依赖和源码归属。Windows 集成测试从独立的 `GameHost/` 创建运行副本，使用当次构建的运行时和模组包。 [分层检查](../build/Check-LayerDependencies.ps1) · [脚本模块](../Game/Survivalcraft.Scripting/)

窗口宿主通过 `IWindowHost` 驱动原生窗口循环，提供逻辑尺寸、实际帧缓冲尺寸和图形上下文。引擎控制帧调度和共享设备的关闭顺序。无窗口工具可提供自己的 OpenGL ES 上下文。音频宿主提供 `IOpenAlDevice` 工厂，`Mixer` 负责音源和 PCM 缓冲区。输入宿主提交设备采样，共享层维护按键、指针、手柄槽位和断线清理。 [窗口宿主](../Engine/Runtime/Services/IWindowHost.cs) · [渲染上下文](../Engine/Runtime/Graphics/Device/IGraphicsContext.cs) · [音频设备](../Engine/Runtime/Audio/IOpenAlDevice.cs)

共享图形运行时在 `Engine/Runtime/Graphics/` 内按设备、状态、缓冲区、纹理、渲染目标、着色器、批处理和模型组织。窗口宿主提供图形上下文，渲染与资源生命周期由共享层管理。媒体读取按音频、图像、模型、字体归档。 [共享运行时](../Engine/Runtime/)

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

2. **窗口创建** [Window.cs](../Engine/Runtime/Services/Window.cs)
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
| **Subsystem** | 项目内管理某类服务的子系统 | `Project.FindSubsystem<T>()` | SubsystemTerrain、SubsystemTime |

`Project` 负责构建、更新期间的实体挂接以及项目释放。子系统查询在 `Project.Subsystems.cs`，实体索引和集合变更在 `Project.Entities.cs`，模板数据的加载和保存位于 `Project.Persistence.cs`。加载、组件初始化、实体附加和移除事件由各自的 `Project` 实例发布。游戏启动世界时在该实例上注册模组处理器。 [实体项目](../EntitySystem/EntitySystem/GameEntitySystem/Project.cs) · [世界运行与存档](../Game/Survivalcraft/Managers/Worlds/README.md)

### 数据驱动设计

内置实体、组件、子系统和项目模板由 YAML 加载。模板之间使用稳定 ID 引用。常规方块由 YAML 选择共享实现，专用方块、组件和子系统的 C# 类通过特性绑定相应 ID。启动时校验引用与绑定，再构造运行时数据库。世界存档和联机项目数据通过名称引用模板。[模板规则](../Game/Survivalcraft/Content/Config/README.md#模板规则)

构建时从 C# 特性生成内置资源绑定表和实例工厂，并报告无效、缺失的子系统绑定或重复的 ID。启动资源校验检查生成的绑定是否能与 YAML 对应。带资源绑定的内置方块、组件和子系统由生成的工厂创建。外部模组类型通过原有的反射入口加载。

本体和模组的方块定义共用注册表。方块配置、行为、能力接口与版本迁移的约定见 [方块开发规范](BlockDevelopment.md)。

玩家交互由 `InteractionRaycaster` 查询目标。`PlayerBlockInteraction` 按优先级分派本地动作。联机玩家的选槽、挖掘、瞄准、交互、近战、进食、蓄力和丢弃请求进入同一队列，由 `ReplicatedPlayerActions` 按收到的顺序处理。进食和铁锤蓄力由玩家模板挂载的组件执行，服务端接受请求后才向其他玩家广播结果。`PendingMinerActions` 保存等待动画或回调的目标。`MinerBlockActions` 和 `MinerMeleeActions` 执行世界操作。

`InventoryTransfer` 执行格位之间的移动、交换和处理。库存界面负责输入、提示和本地预测，联机包负责定位库存与同步结果。调用方把格位和数量传给同一套转移逻辑。

渲染、路径、实体生成、电路、植物和方块掉落都通过所属世界的 `BlockRegistrySnapshot` 解析方块索引。掉落表生成经验物品时使用当前世界的经验方块索引。

`WorldItem` 提供掉落物与弹射物共用的世界绑定、渲染参数和运动射线。掉落物正式登记时才占用本世界的编号。移除时先发布原编号的删除消息，然后通知可再次登记物件的回调。弹射物的发射结果、方块行为和联机发布使用登记后接受的实例，模组可在登记时替换或取消候选实例。 [世界物件](../Game/Survivalcraft/Game/Worlds/WorldItem.cs) · [掉落物](../Game/Survivalcraft/Subsystem/Items/SubsystemPickables.cs) · [弹射物](../Game/Survivalcraft/Subsystem/Combat/SubsystemProjectiles.cs)

配方加载先汇总 YAML、动态配方提供器和模组钩子的结果，再按方块注册表发布配方目录。合成台和熔炉使用所属世界的目录，配方手册使用最近发布的目录。模组通过初始化钩子配置配方。若运行期间在游戏线程修改 `CraftingRecipesManager.Recipes`，调用 `PublishRecipes()` 发布修改。合成匹配返回独立的配方副本。

游戏启动层负责接入进程级内容、设置和模板数据库。世界通过 `SubsystemBlocksManager` 拥有方块注册表快照。玩家交互、方块行为、射弹、地形生成、光照和网格构建通过 `GameRuntimeServices` 读取所属世界的方块表。常规地形生成器在 `OnTerrainBrushesCreated` 钩子执行后保留本世界的笔刷集合。新增核心逻辑从调用方或世界读取依赖，界面负责选择操作并提交输入。

`./build/Check-GameDependencies.ps1` 统计核心目录中对全局管理器的直接引用。Windows CI 检查各目录的计数，迁移现有调用后可下调对应基线。脚本按源码文本匹配，类型别名和间接依赖需要在代码审查中检查。

`./build/Check-LayerDependencies.ps1` 用 MSBuild 核对基础库、体素、实体框架和联机传输的项目引用，确保这些项目可以在无宿主环境中构建。新增平台时在 `Platforms/` 提供宿主实现。地形生成器可以通过 `ISectionTerrainContentsGenerator` 直接按坐标生成分段。需要跨高度上下文的规则使用整列生成流程，流送器在生成后按高度保留活跃分段。两种生成器共用 `Engine.Voxels` 的存储、窗口和编码。

`./build/Get-ProjectSourceInventory.ps1` 清点整个工作区的文本、资产和已从工作区移除的受版本控制文件。用 `-Area` 可以核对指定层的文件名、行数和内容哈希。

内部实现可按职责使用分层命名空间，例如 `Game.Gameplay` 中的玩家交互和射线查询。公开给模组使用的类型保留完整类型名。移动内部类型前检查 YAML、存档和反射入口中的类型名引用。

**加载流程**：
1. `DatabaseManager` 在模组配置完成后校验依赖并发布模板默认值。读档与创建实体时复制模板参数，再应用各自的覆盖值。
2. `Project` 创建和初始化挂载的子系统与实体，根据实际挂载项检查缺失依赖和依赖环。
3. `Project` 调用 `BindDependencies()`，按依赖顺序加载子系统状态，然后加载实体状态。
4. `Project` 调用 `OnProjectReady()`，再通知现有的项目加载钩子。`SubsystemUpdate` 逐帧调度 `IUpdateable` 实例。

`SubsystemTime.GameTime` 推进世界模拟，受暂停和睡眠加速影响。`SubsystemUpdate.ElapsedUpdateTime` 每个画面帧只累计一次帧间隔，用于玩家加载和重生等待。手动步进时，会话时间累计传入的时长。调度器在更新开始时取出待处理的注册变更，回调产生的新变更留给下一次更新。

## 6. 跨平台策略

### 共享代码 + 平台项目

```
Engine/Foundations/Core/   # 平台契约和无宿主基础服务
Engine/Runtime/             # 共享引擎代码
Platforms/Shared/Engine/    # 多个宿主共用的原生适配
Platforms/Android/Engine/   # Android 窗口、输入和文件适配
Platforms/Browser/Engine/   # 浏览器窗口、输入和文件适配
```

### 条件编译

各平台工程选入对应的适配源码。`Engine.Core` 声明存储、剪贴板、浏览器、文件关联和网络探测契约，`Engine.Runtime` 负责窗口、输入、图形上下文和音频生命周期，宿主使用原生库实现。现有共享源码仍使用部分平台编译符号。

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

内置方块字段见 [方块资源 README](../Game/Survivalcraft/Content/Config/Blocks/README.md)。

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
| `WorldsManager` | 枚举、新建、导入和导出存档，校验并恢复快照 |
| `GameManager` | 打开、更新、关闭当前世界，采集并按顺序写入快照 |

## 10. 专项技术文档

* [生物模型系统](CreatureModelSystem.md) - 生物 3D 模型的骨骼、网格、动画、渲染
* [地形系统](TerrainSystem.md) - 地形的数据结构、更新、生成、渲染、序列化、主动变更
* [UI 界面系统](UiSystem.md) - 游戏 UI 界面的管理器、布局流程、主要容器组件、使用示例
