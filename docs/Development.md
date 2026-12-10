# Survivalcraft API 开发文档

## 开始

1. 如果未安装 .NET 10 SDK，请到 [官网](https://dotnet.microsoft.com/download/dotnet/10.0) 下载安装
2. 如果此仓库不在本地，请使用 Git 克隆此仓库

    ```bat
    git clone https://atomgit.com/SC-SPM/SurvivalcraftApi.git
    ```

   > 还没有 Git？[官网下载](https://git-scm.com/downloads)

3. 进入此仓库，使用 [Visual Studio](https://visualstudio.microsoft.com/) 或 [Rider](https://www.jetbrains.com/zh-cn/rider/) 打开 `SurvivalcraftApi` 目录中的 `SurvivalcraftApi.sln`
4. 如果只是在 Windows 系统上进行调试，请在 Windows 以外的文件夹上右键，点击 `卸载项目`，之后在 Windows 文件夹中的 `Survivalcraft.Windows` 项目上右键，点击 `构建所选项目`，最后启动调试即可

## 构建游戏本体

**Windows**：在仓库根目录执行 `dotnet build Platforms/Windows/Game/Survivalcraft.Windows.csproj -c Release`。普通构建会生成 `Content.zip`，联机客户端随共享游戏库构建。

在仓库根目录发布 Windows 游戏：

```powershell
dotnet publish Platforms/Windows/Game/Survivalcraft.Windows.csproj -c Release
```

**Linux**：直接构建 `Survivalcraft.Linux` 项目，联机客户端随共享游戏库构建。

**Android**：  
要生成 Android 系统上的 `APK` 安装包，请在 `Survivalcraft.Android` 项目上右键，点击 `加载项目`，再点击`归档以用于发布`，之后按提示操作

> 过程中，如果报错未安装相应功能，请按提示完成安装，以下其他平台同理

**网页版**：  
直接构建相应的 `Survivalcraft.Browser` 项目即可  
如果要生成最终用于发布的网页版，请在解决方案根目录运行 `.\scripts\PublishSurvivalcraftBrowser.bat`

**iOS**：  
另见 [BuildIOS.md](BuildIOS.md)

**nupkg 引用包**：  
在解决方案根目录运行 `.\scripts\PackNugetPackages.bat`

## 独立世界服务端

在服务器或本机终端发布 .NET 10 服务端。发布目录包含所需的 `Content.zip`。

```powershell
dotnet publish Servers/Survivalcraft.DedicatedServer/Survivalcraft.DedicatedServer.csproj -c Release -o ./server
dotnet ./server/Survivalcraft.DedicatedServer.dll --data-dir ./server-data --world "My World" --port 28887 --autosave-interval 60
```

发布前可运行 `pwsh -NoProfile -File build/Check-ServerLayer.ps1 -VerboseOutput`，确认 Authoritative.Contracts、Hosting、GameAdapter 和进程入口的项目引用仍符合服务端边界。该检查只读取项目文件，不启动游戏窗口。

发布后可运行 `pwsh -NoProfile -File build/Check-DedicatedServerPublish.ps1 -PublishDirectory ./server`，检查必需程序集和 `.deps.json`，并确认 GLTF、音频解码器、平台宿主和窗口依赖没有进入专用服务器发布目录。当前服务端仍通过 GameAdapter 使用共享 `Survivalcraft.dll` 和 `Engine.dll`，该清单检查的是可选客户端依赖边界。GameAdapter 只保留公开宿主转接，权威初始化代码位于 `Game/Survivalcraft/Server`，后续会继续把这部分抽到独立权威程序集。

启动成功后，服务端会输出 `READY` 和实际 UDP 端口。使用支持 UDP 的原生游戏客户端，在直接连接入口输入服务端的 IPv4 地址和端口。服务端默认在所有 IPv4 网卡的 `28887` 端口监听。仅需本机访问时可用 `--listen-address 127.0.0.1` 收窄监听范围。跨机器部署时在防火墙放行 UDP 28887。服务端在路由器后由公网访问时，将公网 IPv4 的 UDP 28887 转发到服务端。自定义端口时使用相应的 UDP 端口。

独立服务端当前只加载内置游戏内容。输入 `stop` 或按 Ctrl+C 会保存世界并退出，Linux 服务管理器也可用 SIGTERM 停止服务。
服务端使用无头运行模式，不创建窗口和图形设备。当前发布仍包含共享游戏程序集，模型和动画资源在服务端启动时只保留配置元数据，后续会继续收敛服务端程序集依赖。

## 中心服务与中继服务

需要跨公网穿透时，先部署中心服务，再部署一个或多个中继服务。中心服务使用 ASP.NET Core 的 `ASPNETCORE_URLS` 监听 HTTP，生产环境应配置 `CenterServer__RelayToken`，并让中继使用相同令牌。

```powershell
dotnet publish Servers/Survivalcraft.CenterServer/Survivalcraft.CenterServer.csproj -c Release -o ./center
$env:ASPNETCORE_URLS = "http://0.0.0.0:28900"
$env:CenterServer__RelayToken = "change-this-token"
dotnet ./center/Survivalcraft.CenterServer.dll
```

中继服务的参数依次为监听 UDP 端口、中心服务地址、中继令牌、公网主机名或地址、公网 UDP 端口和中继标识。公网防火墙需要放行中心服务的 HTTP 端口和中继服务的 UDP 端口。

```powershell
dotnet publish Servers/Survivalcraft.RelayServer/Survivalcraft.RelayServer.csproj -c Release -o ./relay
dotnet ./relay/Survivalcraft.RelayServer.dll 28888 http://center.example:28900 change-this-token relay.example.com 28888 relay-1
```

客户端通过中心服务获取中继候选，房主和加入者再使用中继 UDP 端口交换游戏数据。中心服务和中继服务可以部署在不同主机上。

浏览器客户端使用 WebTransport 网关接入中继。网关需要 HTTPS 证书，并通过 HTTP/3 提供可靠双向流。网关内部把浏览器的长度分帧数据桥接到 UDP 中继的 `DataToHost` 和 `DataToPeer` 消息。

```powershell
dotnet publish Servers/Survivalcraft.WebTransportGateway/Survivalcraft.WebTransportGateway.csproj -c Release -o ./webtransport
$env:SC_WEBTRANSPORT_PORT = "28901"
$env:SC_WEBTRANSPORT_CERTIFICATE = "C:\certs\gateway.pfx"
$env:SC_WEBTRANSPORT_CERTIFICATE_PASSWORD = "change-this-password"
$env:SC_WEBTRANSPORT_ALLOWED_ORIGIN = "https://game.example"
$env:SC_RELAY_HOST = "127.0.0.1"
$env:SC_RELAY_PORT = "28888"
dotnet ./webtransport/Survivalcraft.WebTransportGateway.dll
```

浏览器连接地址使用 `https://gateway.example:28901/transport?room=ABCD`。WebTransport 只在安全上下文中可用，公网部署必须使用浏览器信任的证书，并在防火墙放行 HTTP/3 的 UDP 28901。
浏览器页面默认连接当前站点的 `/transport`，跨站部署时在页面加载游戏脚本前设置 `globalThis.WEBTRANSPORT_GATEWAY_URL = "https://gateway.example:28901/transport"`。房间码通过游戏内的 `relay@任意地址#ABCD` 或四位数字入口传入，网关只负责传输桥接，不保存世界状态。

## Windows 测试

```powershell
# 不启动游戏，不需要联机服务、外部模组或 TestMods
dotnet test tests/Survivalcraft.UnitTests/Survivalcraft.UnitTests.csproj -c Release

# 游戏启动和本机联机冒烟测试：需要可启动游戏的 Windows 图形环境
dotnet test tests/Survivalcraft.Test/Survivalcraft.Test.csproj -c Release --filter 'FullyQualifiedName=Survivalcraft.Test.GameStartupTest.TestWorldCreation|FullyQualifiedName=Survivalcraft.Test.GameStartupTest.TestServerConnection'
```

该入口支持 MSBuild 默认并行构建。集成测试使用已经编译的游戏宿主执行联机测试，并单独打包游戏内测试驱动。

地形加载性能测量复用 Windows 集成测试的 Release 运行目录。生成该目录后，在 .NET 10 或更新版本的 PowerShell 中运行脚本。每轮启动一个主机，使用 `terrain-streaming-64` 创建新世界，从首次观察到 64 格可视范围开始记录区块内容和网格完成时间、帧数和帧耗时分位数。脚本在网格完成时及再过 120 帧后采集进程内存和区块存储统计。使用 `-RuntimeDirectory` 可为基线指定完整的运行目录，包括对应版本的测试自动化模组。

```powershell
pwsh -File tests/Survivalcraft.Test/ProfileTerrainStreaming.ps1 -Runs 3
```

`Windows validation` 在 GitHub PR 中运行 Windows 构建和不启动游戏的单元测试。`Survivalcraft.Test` 是单独的集成入口，会准备游戏运行文件、测试自动化模组以及 Center/Relay 服务。运行全部用例需要准备本地第三方 `.scmod`，也可以用 `--filter` 选择所需用例。

Subnautica 和 WonderfulEra 两套测试默认不参与编译，因为它们依赖未随仓库提供的输入。要运行其中一套，需准备该套对应的两个夹具项目和实际模组包，再显式启用：

| 测试套件 | MSBuild 参数 | 需要设置的环境变量（指向 `.scmod`） | 夹具项目目录（每个包含同名 `.csproj`） |
| --- | --- | --- | --- |
| Subnautica | `-p:IncludeSubnauticaTests=true` | `SURVIVALCRAFT_SUBNAUTICA_MOD_PATH` | `TestMods/Subnautica/{AccessoryStub,BuildingGenerationStub}/` |
| WonderfulEra | `-p:IncludeWonderfulEraTests=true` | `SURVIVALCRAFT_WONDERFULERA_MOD_PATH` | `TestMods/WonderfulEra/{AccessoryStub,BuildingGenerationStub}/` |

这些夹具和第三方包目前没有仓库内的下载入口，需要从对应测试的维护者处取得。显式启用时，缺少夹具将使构建报错；运行所选测试时，缺少模组包也会失败。

## 模组开发者引用

本体和模组的方块开发流程、资源 ID 规则、版本迁移和验收用例见 [方块开发规范](BlockDevelopment.md)。

1. 首先复制本存储库根目录的 `nuget.config` 文件到您的解决方案目录（和 `.sln` 文件同一层级）

2. 有两种常规方式添加引用包 (nupkg)，请选择您喜欢的方式

    * **推荐：** 在解决方案目录运行以下命令：

    ```bat
    dotnet add package SurvivalcraftAPI.Survivalcraft
    ```

    * 或者手动在`.csproj`文件的`<Project>...</Project>`中添加以下行（下面的版本号可能不是最新的）

    ```xml
    <ItemGroup>
      <PackageReference Include="SurvivalcraftAPI.Survivalcraft" Version="1.9.5.1"/>
    </ItemGroup>
    ```

3. **不推荐以上方法之外的引用方式**
4. 如果网络实在不通畅无法自动完成 nupkg 的下载，可从 [发布页](https://atomgit.com/SC-SPM/SurvivalcraftApi/releases/latest) 下载前缀为`[Nupkgs]`，后缀为`.7z`的压缩包，将其中的所有`nupkg`文件解压到您喜欢的目录，之后按照 [微软官方教程](https://learn.microsoft.com/zh-cn/nuget/hosting-packages/local-feeds) 手动添加
5. 当然还有更麻烦的引用方式，按照上一步提到的方式或其他方式得到 nupkg 后，将其逐一解压，找到其中的`Engine.dll`、`EntitySystem.dll`、`Survivalcraft.dll`，将它们放到你喜欢的位置，在`.csproj`文件的`<Project>...</Project>`中添加以下行（大部分 IDE 支持在图形界面进行该操作，最终达成相同的效果就好）

```xml
<ItemGroup>
  <Reference Include="Engine" HintPath="（在此填写Engine.dll的文件路径，不要括号）" />
  <Reference Include="EntitySystem" HintPath="（EntitySystem.dll的文件路径，不要括号）" />
  <Reference Include="Survivalcraft" HintPath="（Survivalcraft.dll的文件路径，不要括号）" />
</ItemGroup>
```

## AI Agent 开发示例

```
请阅读此文档，帮我做一个在游戏中显示当前天气+距离晴天/下雨还有多久的生存战争插件版模组
https://atomgit.com/SC-SPM/SurvivalcraftApi/raw/SCAPI1.9/docs/HowToDevelopAMod.md
```

> AI Agent： 例如 [OpenClaw](https://openclaw.ai/)、[Claude Code](https://claude.com/product/claude-code)、[OpenCode](https://opencode.ai/)、[CodeBuddy](https://www.codebuddy.cn/) 等

## 开发建议

### 对于插件版开发者
* 新增公开方法需考虑易用性
* 避免引入任何与原版不一致的特性
* 提交前至少构建并启动游戏进入存档，作为最基本的测试
* 将操作系统接口放在对应的 `Platforms/<平台>/Engine/` 下，`Engine/Runtime/` 维护共享的引擎行为
* 不要使用 IDE 的项目属性编辑功能，请手动编辑`.csproj` 文件和 `build/` 目录下的 `.props` 文件

### 对于模组开发者
* 优先考虑新增子系统、组件的形式来添加新功能
* 继承 `ModLoader` 类，使用钩子方法高效介入游戏逻辑
* 使用已内置的 `HarmonyX` 库来注入游戏方法
* 避免覆盖已有类，导致模组不兼容
* 如果有条件，建议使用 IDE 调试运行游戏，开启捕获任何异常，这有助于发现模组中存在但不会出现在日志中的错误
* 如有精力，建议提供国际化字符串（母语 + 英语）

> 接下来建议阅读架构文档：[docs/Architecture.md](Architecture.md)  
> 推荐模组开发者使用示例模组项目开始新模组的开发：[SC-SPM/SurvivalcraftTemplateModForAPI](https://atomgit.com/SC-SPM/SurvivalcraftTemplateModForAPI)

## 本仓库代码风格

### 格式化（源自 .editorconfig）

* **缩进**：4 个空格，不使用 Tab
* **换行符**：CRLF
* **大括号**：同行放置 (K&R 风格)
* **最大行宽**：150 个字符
* **截断分行**：数组元素、参数数量超过 6 个时将它们截断并分行
* **编码**：UTF-8

### 命名规范

| 元素 | 规范 | 示例 |
| --- | --- | --- |
| 属性/公有静态字段/常量 | PascalCase (大驼峰) | `float LastFrameTime { get; set; }` |
| 实例字段 | `m_` 前缀 + camelCase (小驼峰) | `float m_frameBeginTime` |
| 方法 | PascalCase (大驼峰) | `public void Update()` |
| 参数/局部变量 | camelCase (小驼峰) | `float deltaTime` |

### C# 偏好设置

* **避免使用 `var`**：请使用显式类型，例如 `string path = ...` 而非 `var path = ...`
* **禁用可空类型 (Nullable)**：项目使用 `<Nullable>disable</Nullable>`
* **允许不安全代码**：`<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`
* **语言版本**：preview (允许使用 C# 最新特性)

## 错误处理

* 使用 `Log.Error()` 和 `Log.Information()` 进行日志记录
* Mod 中的异常应当被捕获并记录，而不应导致游戏崩溃
* 在文件操作和外部代码调用处使用 `try/catch`

```csharp
try {
    // 操作
}
catch (Exception e) {
    Log.Error($"Failed to load: {e}");
}
```
