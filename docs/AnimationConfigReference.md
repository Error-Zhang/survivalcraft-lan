# 动画 YAML 字段参考

动画配置的目录、命名规则和完整示例见 [Animations README](../Game/Survivalcraft/Content/Config/Animations/README.md)。模型组件的 `AnimationConfigName` 引用 `Animations` 中的英文 ID。各字段按 README 的写法填写。

## 层栈

| 模板 | 层顺序 |
| --- | --- |
| `Simple` | `Base` |
| `Bird`、`FlightlessBird`、`FourLegged`、`Fish` | `Base` → `Head` → `Death` |
| `Human` | `Base` → `Activity` → `Ride` → `Death` |

模板层的 `BoneMask` 和 `BoneMaskExclude` 分别指定纳入与排除的骨骼子树。配置层可用 `Bones` 和 `BonesExclude` 覆盖，`[]` 清空对应列表。

未指定 `Template` 时，`Layers` 直接定义内联层栈，可写 `Order` 和 `BlendMode`。第一层的运行时序号为 0。省略 `Layers` 时使用一个 `Base` 层。

## 动画来源和相位

- `Source` 可写模型内片段、`animation://` 加片段名、动画别名、`driver:` 加驱动器 ID，或 `资源路径#片段名`。为别名设置新值时，规则中显式填写的属性优先。
- `Speed`、`Loop`、`StartPhase`、`EndPhase` 和 `BlendDuration` 接受静态值或表达式。相位范围为 0 至 1，`EndPhase` 须大于 `StartPhase`。
- 事件按 `Events` 中的归一化时间触发。`OnComplete` 用于非循环片段自然结束，`OnInterrupt` 用于非循环片段中途退出。
- 在同一状态轨道中按书写顺序求值。子规则组只在外层 `Condition` 匹配后执行。在 `Animation` 中写别名可复用片段配置。

### 参数插值

`Source` 中的 `[参数名]` 从运行时字符串参数取值。用 C# 的 `AnimationController.Parameters.SetString` 设置，例如 `RandomIdleEvent`。也可用 `[SpeedAbs]` 等数值参数编写速度、相位与条件表达式。

```yaml
Animations:
  Fox:
    Template: FourLegged
    States:
      Gait:
        Layer: Base
        Rules:
          - Condition: 'true'
            Animation:
              Source: 'animation://[RandomIdleEvent]'
              Speed: '[SpeedAbs] / [WalkSpeed]'
```

## 根运动

`RootMotion` 写在具体动画下。`SourceBone` 指定提取运动的骨骼。可省略 `Translation`、`Scale` 或 `Physics`。

### Translation

| 字段 | 默认值 | 说明 |
| --- | --- | --- |
| `Mode` | `None` | `None`、`Blend`、`AddImpulse` 或 `Override` |
| `BlendMethod` | `SmoothDamp` | `SmoothDamp`、`WeightedAverage` 或 `SpringDamper` |
| `SmoothTime` | `0.3` | 平滑阻尼时间 |
| `BlendWeight` | `0.5` | 加权平均的混合权重 |
| `SpringStiffness` | `100` | 弹簧刚度 |
| `SpringDamping` | `10` | 弹簧阻尼 |
| `ImpulseMethod` | `Average` | `Average`、`Peak` 或 `Weighted` |
| `ImpulseScale` | `1` | 冲量倍率 |
| `ImpulsePhase` | `-1` | 冲量相位，`-1` 表示自动选择 |
| `ImpulseOverride` | 省略 | 指定实体本地轴上的冲量向量 |
| `ImpulseSpeedOverride` | 省略 | 指定实体本地轴上的冲量速度向量 |
| `VelocityMask` | `[1, 1, 1]` | 各轴的根运动系数 |
| `MaxSpeed` | `20` | 速度上限 |
| `MaxImpulse` | `50` | 冲量上限 |

### Scale

| 字段 | 默认值 | 说明 |
| --- | --- | --- |
| `Mode` | `None` | `None` 或 `Override` |
| `Source` | `Animation` | `Animation` 从根骨骼取值，`Fixed` 使用 `Value` |
| `Value` | 省略 | 固定缩放向量 |
| `BlendDuration` | `0.2` | 缩放过渡时长 |
| `MinScale` | 省略 | 各轴的最小缩放 |

### Physics

所有字段默认 `false`。

| 字段 | 说明 |
| --- | --- |
| `DisableGravity` | 动画生效期间暂停重力 |
| `DisableTerrainCollision` | 暂停地形碰撞 |
| `DisableInputMovement` | 暂停输入移动 |
| `ClearVelocityOnExit` | 结束时清空速度 |
| `DisableAirDrag` | 暂停空气阻力 |
| `DisableWaterDrag` | 暂停水中阻力 |
| `DisableGroundDrag` | 暂停地面阻力 |

根运动、驱动器和 C# 事件回调见 [动画进阶主题](AnimationAdvancedTopics.md)。
