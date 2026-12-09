# 标准模组开发规范

## 模组边界

标准模组通过模组清单声明身份、版本、API 版本、依赖和加载顺序。权威玩法数据通过配置、资源和明确的运行时契约接入。模组 UI 通过设置描述和编辑器能力名接入。

`Survivalcraft.Mods.Contracts` 只包含格式无关的清单和设置描述。DedicatedServer 可以加载它。`Survivalcraft` 负责模组运行时和游戏适配。平台宿主和客户端程序集负责 Widget、窗口、输入和渲染。

## 标准工程结构

标准模组工程应把源码、配置和资源分开管理，生成 `.scmod` 时保持以下根目录结构。

```text
ExampleMod/
├── ExampleMod.csproj
├── modinfo.json
├── modsettings.json       # 可选，根节点必须是设置数组
├── Source/                 # ModLoader、子系统、组件和联机适配
└── Assets/                 # Blocks、Recipes、Entities、UI、语言和贴图等配置资源
```

`modinfo.json` 必须声明 `Name`、`Version`、`ApiVersion`、`ScVersion` 和 `PackageName`。`PackageName` 是稳定身份，发布后不得重命名。依赖使用包名和版本范围声明，版本范围应采用 NuGet 或 SemVer 形式。发布前可使用 `Survivalcraft.Mods.Contracts.ModManifestValidator` 做无窗口结构校验。

源码项目只引用公开的 Survivalcraft API 和需要的 Contracts。模组不引用平台宿主、窗口实现或 Widget 的内部类型。模组 UI 使用设置契约中的 `Editor` 能力名和 `EditorProperties`，运行时 Widget 由游戏编辑器工厂创建。

## 设置配置

新的设置描述使用 `Settings` 数组。每个页面必须有不含 `/` 的 `Id` 和 `Items` 数组。设置项使用 `Id`、`Type`、`Default`、`Editor` 和 `EditorProperties`。`Type` 保留为契约字符串，运行时负责解析。`Editor` 使用编辑器能力名，模组不直接依赖游戏 Widget 的 CLR 全限定名。

```json
[
  {
    "Id": "Gameplay",
    "Title": "Gameplay",
    "Items": [
      {
        "Id": "KeepInventory",
        "Type": "System.Boolean",
        "Default": true,
        "Editor": "boolean"
      }
    ]
  }
]
```

服务端只读取设置描述和持久化值。客户端 UI 层把契约节点绑定到编辑器工厂。未知编辑器能力应记录诊断并使用值类型默认编辑器。

## 测试要求

模组应为配置解析、默认值、依赖版本和权威玩法逻辑提供最小单元测试。涉及联机的逻辑还要覆盖服务端权威结果和客户端重连后的状态恢复。测试不得依赖窗口或真实 GPU 上下文。
