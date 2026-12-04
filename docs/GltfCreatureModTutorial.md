# glTF 生物资源配置

在本仓库中可用 glTF/GLB 模型、动画和实体 YAML 添加生物。有额外行为时，可通过 C# 组件扩展动画。

## 目录

1. [概述](#1-概述)
2. [前置要求](#2-前置要求)
3. [资源位置](#3-资源位置)
4. [项目结构详解](#4-项目结构详解)
5. [实体模板配置](#5-实体模板配置)
6. [动画配置文件](#6-动画配置文件)
7. [添加自定义行为（C# 代码）](#7-添加自定义行为c-代码)
8. [构建与验证](#8-构建与验证)
9. [相关参考](#9-相关参考)

---

## 1. 概述

### glTF 模型的优势

与游戏原有的 `.dae`（Collada）模型相比，glTF 模型具有以下优势：

- **关键帧动画支持**：直接使用模型文件中自带的动画片段，无需 C# 代码手动驱动骨骼
- **数据驱动**：用模型、动画 YAML 和实体 YAML 定义内置生物
- **丰富的模型资源**：可利用大量公开的 glTF 模型资源（如 [glTF-Sample-Assets](https://github.com/KhronosGroup/glTF-Sample-Assets)）
- **标准化格式**：glTF 是 Khronos 制定的 3D 资源标准

### 支持的模型格式

| 格式 | 扩展名 | 说明 |
|------|--------|------|
| glTF | `.gltf` + `.bin` + 贴图文件 | 文本格式，外部资源引用 |
| GLB | `.glb` | 二进制格式，所有资源打包在单文件中 |
| Collada | `.dae` | 游戏原有格式，仍支持但建议使用 glTF |

---

## 2. 前置要求

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- 一个包含骨骼绑定的 glTF 或 GLB 模型文件（需带动画片段）

---

## 3. 资源位置

以 `Game/Survivalcraft/Content/` 为根目录。

| 文件 | 用途 |
| --- | --- |
| `Assets/Models/YourCreature/Creature.gltf` | 模型，引用的二进制文件和贴图放在同一目录 |
| `Config/Entities/020-Land Animals.yml` | 陆地动物模板，按实体用途选择同目录的定义文件 |
| `Config/Entities/000-Display.yml` | 图鉴分类与显示顺序 |
| `Config/Animations/040-Quadrupeds.yml` | 四足动物的动画配置 |
| `Config/Lang/zh-CN.json`、`en-US.json` | `Database` 下的显示名和描述 |

模组可在 `Assets/Animations/` 下发布独立动画 YAML。模组新增实体或组件模板时，使用 `ModLoader.ConfigureDatabase` 注册，内置实体 YAML 由内置包的文件清单加载。

## 4. 项目结构详解

### 模型文件

将 glTF 模型文件放入 `Assets/Models/` 目录：

- **glTF 格式**：保持 `.gltf`、`.bin`、贴图文件的目录结构
- **GLB 格式**：单个 `.glb` 文件即可

游戏中通过 `ModelName` 参数引用，路径不含扩展名：

```yaml
ModelName: Models/YourCreature/Creature # 引用 Assets/Models/YourCreature/Creature.gltf
```

### 模型中的动画片段

游戏会自动加载 glTF 文件中的所有动画片段。在动画配置文件中，通过动画片段名称引用它们。

查看模型中的动画片段名称：可以使用 [gltf-report](https://github.com/nicebyte/gltf-report) 或任何 glTF 查看器。

## 5. 实体模板配置

在 `Config/Entities/020-Land Animals.yml` 的 `Creatures` 下追加条目。通用组件来自 `LandAnimal`，带参数的组件在列表项下展开。

```yaml
Creatures:
  # 示例生物
  YourCreature:
    Inherit: LandAnimal                         # 复用陆地动物的通用配置
    Components:
      - Body:
          BoxSize: [0.6, 0.6, 0.6]               # 碰撞盒尺寸
          Mass: 40                               # 沿用 Body 模板的浮点类型
      - Locomotion:
          WalkSpeed: 5
          TurnSpeed: 10
      - FourLeggedModel:
          ModelName: Models/YourCreature/Creature
          AnimationConfigName: YourCreature      # Config/Animations 中的配置 ID
      - Creature:
          Category: LandOther
          DisplayName: '[DisplayName:YourCreature]'
          Description: '[Description:YourCreature]'
```

需要刷怪蛋时，在 `Config/Blocks/110-Spawner Eggs.yml` 的 `egg.EggTypes` 下添加条目，`Creature` 填 `YourCreature`。自然生成规则写到 `Config/CreatureSpawns/`。

## 6. 动画配置文件

在 `Config/Animations/040-Quadrupeds.yml` 中定义动画。模型组件的 `AnimationConfigName` 填 `YourCreature`。

```yaml
Animations:
  # 自定义生物
  YourCreature:
    Template: FourLegged
    RootBoneRotation: 180
    ModelScale: 0.01
    Animations:
      Idle: animation://Survey
      Walk:
        Source: animation://Walk
        Speed: '[SpeedAbs] * 0.65'
      Run:
        Source: animation://Run
        Speed: '[SpeedAbs] * 0.5'
    States:
      Gait:
        Layer: Base
        Rules:
          - Condition: '[IsDead]'
          - Condition: '[SpeedAbs] > 0.7 * [WalkSpeed]'
            Animation: Run
          - Condition: '[SpeedAbs] > 0.3'
            Animation: Walk
          - Condition: 'true'
            Animation: Idle
```

模板、字段和继承规则见 [动画 YAML 字段参考](AnimationConfigReference.md)。

## 7. 添加自定义行为（C# 代码）

当纯数据驱动不够灵活时，可以编写 C# 组件实现自定义行为。同步动画参数/处理动画事件有两种方式：

- **动画参与者（推荐）**：继承 `ComponentAnimationParticipant`，override `SyncAnimationParameters`/`HandleAnimationEvent`/`OnControllerCreated`。挂在实体上即可参与动画，**不替换模型组件类**，组合式扩展，可挂多个互不干扰。适合只需追加少量参数同步或事件处理的场景。
- **自定义模型组件**：继承 `ComponentCreatureModel`，override 同名方法。替换模型组件 `Class`，侵入性强，单继承。适合需要大量改写模型渲染逻辑的场景。

两者最终都把参数写入同一个 `AnimationController.Parameters`，状态规则据此切换动画。下面先讲推荐方式（参与者），再讲重量级方式（自定义模型组件）。

### 7.1 注册组件

内置 C# 组件放在 `Game/Survivalcraft/Component/`。在具体类上加 `[ComponentTemplate("YourJumpController")]`，再在 `Config/Components/` 以同名 ID 声明模板。模组将类和模板通过各自的 `ModLoader.ConfigureDatabase` 注册。

### 7.2 动画参与者（推荐方式）

继承 `ComponentAnimationParticipant`，挂在实体上即可参与动画。`OnControllerCreated`/`SyncAnimationParameters`/`HandleAnimationEvent` 三个钩子均带 `AnimationController` 参数（独立组件无该属性，由 `ComponentModel` 传入，避免每帧 `FindComponent` 开销）；`ShouldApplyTo` 带 `ComponentModel` 参数用于多 model 过滤。依赖在 `Load` 里自取，不要缓存到基类没提供的字段。

```csharp
using Engine.Animation;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game;

/// <summary>跳跃相位状态机参与者：维护 JumpPhase 参数驱动三段滞空动画。</summary>
[ComponentTemplate("YourJumpController")]
public class ComponentYourJumpController : ComponentAnimationParticipant
{
    private ComponentCreature m_creature;

    public override void Load(ValuesDictionary valuesDictionary, IdToEntityMap idToEntityMap)
    {
        base.Load(valuesDictionary, idToEntityMap);
        m_creature = Entity.FindComponent<ComponentCreature>(true); // 依赖自取
    }

    // 多 model 过滤：仅参与有 controller 的 model（服装 model 无 controller 自动排除）
    public override bool ShouldApplyTo(ComponentModel componentModel)
        => componentModel.AnimationController != null;

    // 控制器就绪：设置状态机初始参数（规则首帧评估前需已存在）
    public override void OnControllerCreated(AnimationController controller)
    {
        controller.Parameters.SetString("JumpPhase", "Ground");
    }

    // 每帧同步：写参数驱动状态规则（须在 controller.Update 之前，系统已保证）
    public override void SyncAnimationParameters(AnimationController controller)
    {
        var body = m_creature.ComponentBody;
        // ... 根据游戏状态计算 JumpPhase ...
        controller.Parameters.SetString("JumpPhase", jumpPhase);
    }

    // 事件转发：响应 onComplete trigger 等
    public override void HandleAnimationEvent(AnimationController controller, AnimationEvent evt)
    {
        switch (evt.Name)
        {
            case "JumpStartComplete": /* 推进相位 */ break;
            case "JumpLandComplete": /* 重置相位 */ break;
        }
    }
}
```

**生命周期**（由 `ComponentModel` 驱动，无需手动订阅事件）：

| 钩子 | 触发时机 | 用途 |
|------|----------|------|
| `ShouldApplyTo` | `OnEntityAdded` 收集时（每个 model 各一次） | 决定是否纳入该 model；多 model 实体限定目标 |
| `OnControllerCreated` | `OnEntityAdded`（补发）+ 每次换模型 `SetModel` | 设状态机初值、注册 IK 链、缓存 controller |
| `SyncAnimationParameters` | 每帧 `Animate` 内、`controller.Update` 之前 | 同步参数 |
| `HandleAnimationEvent` | `AnimationController.OnAnimationEvent` 触发时 | 响应事件 |

> `OnControllerCreated` 会触发两次（首次 `OnEntityAdded` 补发 + 换模型重发）。实现须**幂等**——重复设初值/重复注册 IK 应无害（IK 链注册内部去重）。

> **多 model 实体必读**：每个 `ComponentModel` 独立收集参与者，默认全部纳入 → 参与者每帧被它的每个 model 调一次。若 `SyncAnimationParameters` 有状态推进（如本例 `m_prevOnGround` 边沿检测），被多个 model 调用会一帧推进多次 → 相位机错乱。**必须 override `ShouldApplyTo` 限定到单一 model**（如 `=> componentModel.AnimationController != null`），这样每帧只调一次。单 model 实体无需 override。

#### 在实体模板挂载参与者

先在 `Config/Components/070-Rendering.yml` 登记模板。组件没有额外参数时用空映射。

```yaml
Components:
  # 跳跃动画参与者
  YourJumpController: {}
```

在实体的 `Components` 列表追加 `- YourJumpController`。参与者在 `OnEntityAdded` 收集。

### 7.3 自定义模型组件（替代方案）

自定义模型组件负责同步游戏状态到 AnimationController 的参数：

```csharp
using Engine.Animation;

namespace Game;

public class ComponentYourCreatureModel : ComponentCreatureModel
{
    public override void SyncAnimationParameters()
    {
        // 必须调用基类方法——它同步了大量内置参数
        // 包括：Speed, SpeedAbs, DeathPhase, IsDead, WalkSpeed, LookAngleX/Y 等
        base.SyncAnimationParameters();

        var controller = AnimationController;
        if (controller == null) return;

        // 添加模组自定义参数（基类不提供的）
        // 通过 Parameters.SetString 设置参数值，触发状态规则评估
        var locomotion = m_componentCreature.ComponentLocomotion;
        float speed = Vector3.Dot(
            m_componentCreature.ComponentBody.Velocity,
            m_componentCreature.ComponentBody.Forward
        );
        float walkSpeed = locomotion?.WalkSpeed ?? 5f;
        string gait = speed > 0.7f * walkSpeed ? "Run" :
                      speed > 0.2f ? "Walk" : "Idle";
        controller.Parameters.SetString("Gait", gait);
    }
}
```

**`SyncAnimationParameters()`** 是关键方法。每帧调用，负责将游戏状态写入 AnimationController 的参数系统。

> **重要**：必须调用 `base.SyncAnimationParameters()`。`base` 是 `ComponentCreatureModel.SyncAnimationParameters`，它同步了大量内置生物参数（Speed, SpeedAbs, DeathPhase, IsDead, WalkSpeed, LookAngleX/Y, BodyHeight 等），不调用会导致基础功能异常。（该方法本身又调 `ComponentModel.SyncAnimationParameters` 空 virtual——基类为未来公共逻辑预留扩展点。）

设置参数值使用 `Parameters.SetString("Gait", "Run")` 或 `Parameters.SetBool("Death", true)`。参数变化通过状态规则的条件表达式间接驱动动画切换。

### 7.4 手动动画控制

对于攻击等特殊动作，可以使用手动动画控制 API：

```csharp
// 强制播放攻击动画
AnimationController.PlayAnimation("UpperBodyAction", "bite", loop: true);

// 攻击结束后释放手动控制，回到状态规则驱动
AnimationController.ReleaseManualControl("UpperBodyAction");

// 检查某个层是否处于手动控制状态
bool isManual = AnimationController.IsManualControl("UpperBodyAction");
```

### 7.5 动画事件处理

在动画配置中定义事件，在 C# 中处理：

```yaml
Animations:
  Bite:
    Source: animation://Bite
    Events:
      - Time: 0.577
        Name: AttackHit
```

```csharp
public class ComponentYourCreatureModel : ComponentCreatureModel
{
    // 基类 ComponentModel.SetModel() 已自动订阅
    // AnimationController.OnAnimationEvent 到 HandleAnimationEvent。
    // 只需 override 此方法即可处理事件。

    public override void HandleAnimationEvent(AnimationEvent animationEvent)
    {
        // 先调用基类：转发给参与者 + 处理内置事件（Footstep、AttackHit 等）
        base.HandleAnimationEvent(animationEvent);

        switch (animationEvent.Name)
        {
            case "MyCustomEvent":
                // 处理自定义事件
                DoSomething();
                break;
        }
    }
}
```

> `ComponentModel.SetModel()` 已自动将 `AnimationController.OnAnimationEvent` 订阅到 `HandleAnimationEvent`（订阅/取消订阅统一在基类处理，生物模型子类不再 override `SetModel`）。`ComponentModel.HandleAnimationEvent` 默认把事件转发给所有参与者；`ComponentCreatureModel` override 时先调 `base`（转发参与者）再处理内置事件。子类只需 override `HandleAnimationEvent`，不要手动订阅。
>
> 若用**参与者方式**（7.2），事件由 `ComponentModel` 转发到 `ComponentAnimationParticipant.HandleAnimationEvent(controller, evt)`，无需继承模型组件。

### 7.6 注册自定义模型组件

在 C# 类上添加 `[ComponentTemplate("YourCreatureModel")]`。在 `Config/Components/070-Rendering.yml` 声明模板及父模板。

```yaml
Components:
  # 自定义生物模型
  YourCreatureModel:
    Inherit: CreatureModel                       # 继承生物模型的默认值
```

在实体条目的 `Components` 中挂载自定义模型。示例保留 `FourLeggedModel` 的挂载名，用 `Use` 选用新的模板。

```yaml
Components:
  - FourLeggedModel:
      Use: YourCreatureModel
      ModelName: Models/YourCreature/Creature
      AnimationConfigName: YourCreature
```

## 8. 构建与验证

```powershell
dotnet build Game/Survivalcraft.Windows/Survivalcraft.Windows.csproj -c Release -t:ValidateResources
```

命令会生成并校验 `Content.zip`。需要检查模型实际姿态和动画时，在游戏中用对应的刷怪蛋生成该实体。

## 9. 相关参考

- [实体 YAML](../Game/Survivalcraft/Content/Config/Entities/README.md)
- [动画 YAML](../Game/Survivalcraft/Content/Config/Animations/README.md)
- [动画配置参考](AnimationConfigReference.md)
- [动画高级主题](AnimationAdvancedTopics.md)
- [生物模型系统](CreatureModelSystem.md)
