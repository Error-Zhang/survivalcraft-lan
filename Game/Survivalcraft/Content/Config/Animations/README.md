# 动画配置

| 文件 | 用途 |
| --- | --- |
| `000-Templates.yml` | 共用动画层、混合方式与骨骼遮罩 |
| `010-Humans.yml` | 人形 |
| `020-Birds.yml` | 飞鸟和走禽 |
| `030-Fish.yml` | 鱼类 |
| `040-Quadrupeds.yml` | 四足动物 |

- 文件名用 `NNN-English Name.yml`。同类配置放在同一文件，条目上方只写中文名称。
- `Templates` 和 `Animations` 分别按英文 ID 定义。模型组件的 `AnimationConfigName` 填动画 ID，`Template` 填模板 ID。
- `Inherit` 引用同一节里的父级 ID，可跨文件。映射递归合并，同名值由子项覆盖，列表整体替换。
- 每层按书写顺序混合。小组开头可写递增的 `Order`（10、20、30），中间项可省略。层没有属性时写 `_`。引用模板时，配置中的 `Layers` 按名称覆盖已有层。
- 规则从上到下取第一条匹配项。用 `Condition: 'true'` 兜底。匹配的规则省略 `Animation` 时停用该层。
- 省略默认值和空字段。向量写成 `[X, Y, Z]`，表达式写成带引号的字符串。
- 模组可在 `Assets/Animations/` 下添加同结构的 YAML。

```yaml
Templates:                               # 可共享的层栈
  # 狐狸模板
  Fox:                                   # 模板 ID
    Inherit: FourLegged                  # 父模板，可省略
    RequiredBones: [Hips, Head]           # 模型需要的骨骼，可省略
    Layers:
      Base: _                            # 沿用默认的 Override 混合
      Head:
        Order: 10                        # 可省略，按声明顺序插入
        BlendMode: Additive              # Override 覆盖或 Additive 叠加
        BoneMask: [Head]                  # 影响指定骨骼及后代
        BoneMaskExclude: [Jaw]            # 从影响范围中排除指定子树
        Weight: 0.8                      # 层权重，默认 1

Animations:                              # 模型的动画配置
  # 红狐动画
  RedFox:                                # 填入模型组件的 AnimationConfigName
    Template: Fox                        # 选择模板，省略时用内联层
    RootBoneRotation: [0, 90, 0]          # 根骨骼校正角度，可用单值表示绕 Y
    RootBoneTranslation: [0, 0, 0]        # 根骨骼平移，沿模型本地轴
    ModelScale: 1                        # 模型缩放，默认 1
    BoneAliases:                          # 代码引用名对应模型中的实际骨骼
      Hand1: FrontFoot_L
    Parameters:                          # 初始数值或布尔参数，运行中可由 C# 更新
      WalkSpeed: 1
    Layers:                              # 已选模板的同名层覆盖，或直接定义内联层
      Head:
        Bones: [Head]                     # 覆盖骨骼遮罩，[] 清空
        BonesExclude: [Jaw]               # 覆盖排除列表，[] 清空
        Weight: 0.9                      # 覆盖权重
        BlendCurve: smoothstep            # linear 或 smoothstep
        Driver:
          Type: LookAt                    # 已注册的驱动器 ID
          Properties:                     # 驱动器的 C# 属性和值
            TargetBoneName: Head
    Animations:                          # 可在多条状态规则中引用的别名
      Idle: animation://Idle             # 只设 Source 时可以简写
      Walk:
        Source: animation://Walk         # 模型片段、别名、driver:驱动器名或外部资源名
        Speed: '[SpeedAbs] / [WalkSpeed]' # 播放速度，默认 1
        Loop: true                       # 是否循环，默认 true
        StartPhase: 0                    # 起始相位，0 至 1
        EndPhase: 1                      # 结束相位，0 至 1
        PreservePose: false              # 是否保留上一动画姿势
        BlendDuration: 0.3               # 过渡秒数
        RootBoneRotation: [0, 90, 0]      # 此动画的根骨骼旋转覆盖
        RootBoneTranslation: [0, 0, 0]    # 此动画的根骨骼平移覆盖
        Events:
          - Time: 0.3                    # 触发相位，0 至 1
            Name: Footstep               # 事件名
            Data: FrontLeft              # 可选的事件字符串
      Jump:
        Source: animation://Jump
        Loop: false
        OnComplete:                      # 非循环动画自然播放完毕
          Type: trigger                  # 触发事件
          Name: JumpComplete             # 事件名
          Data: land                     # 可选事件数据
        OnInterrupt:                     # 非循环动画提前退出，字段同 OnComplete
          Type: trigger
          Name: JumpInterrupted
        RootMotion:                      # 动画驱动的位移、缩放与物理配置
          SourceBone: Hips               # 动作来源骨骼，省略时自动选取
          Translation:
            Mode: AddImpulse             # None、Blend、AddImpulse 或 Override
            ImpulsePhase: 0.2            # 冲量触发相位
            VelocityMask: [0, 1, 0]      # 只作用于 Y 轴
    States:                              # 每个状态轨道控制一个层
      Gait:
        Layer: Base                      # 所控制的层
        Rules:
          - Condition: '[IsOnGround]'    # 条件表达式
            Rules:                       # 子规则组，与 Animation 二选一
              - Condition: '[SpeedAbs] > 0.2'
                Animation: Walk          # 可用对象覆盖该别名的参数
              - Condition: 'true'
                Animation: Idle
          - Condition: 'true'
            Animation: Jump

  # 银狐动画
  SilverFox:
    Inherit: RedFox                      # 父动画配置 ID
    Parameters:
      WalkSpeed: 1.2                     # 只覆盖有差异的参数
```

`Layers` 直接定义内联层时也支持 `Order` 和 `BlendMode`。驱动器动画可用 `DriverArgs` 映射传入该次播放的参数。

根运动的可用字段、表达式和参数插值见 [动画配置参考](../../../../../docs/AnimationConfigReference.md)。
