# 标准模组开发规范

## 模组边界

标准模组通过模组清单声明身份、版本、API 版本、依赖和加载顺序。权威玩法数据通过配置、资源和明确的运行时契约接入。模组 UI 通过设置描述和编辑器能力名接入。

`Survivalcraft.Mods.Contracts` 只包含格式无关的清单和设置描述。DedicatedServer 可以加载它。`Survivalcraft` 负责模组运行时和游戏适配。平台宿主和客户端程序集负责 Widget、窗口、输入和渲染。

## 设置配置

新的设置描述使用 `Settings` 数组。每个页面必须有不含 `/` 的 `Id` 和 `Items` 数组。设置项使用 `Id`、`Type`、`Default`、`Widget` 和 `WidgetProperties`。`Type` 保留为契约字符串，运行时负责解析。`Widget` 使用编辑器能力名，模组不直接依赖游戏 Widget 的 CLR 全限定名。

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
        "Widget": "boolean"
      }
    ]
  }
]
```

服务端只读取设置描述和持久化值。客户端 UI 层把契约节点绑定到编辑器工厂。未知编辑器能力应记录诊断并使用值类型默认编辑器。

## 测试要求

模组应为配置解析、默认值、依赖版本和权威玩法逻辑提供最小单元测试。涉及联机的逻辑还要覆盖服务端权威结果和客户端重连后的状态恢复。测试不得依赖窗口或真实 GPU 上下文。
