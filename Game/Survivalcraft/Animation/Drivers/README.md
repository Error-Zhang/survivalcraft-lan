# 动画驱动

按生物和动作实现行走、飞行、攻击、死亡等模型动画。

## 文件说明

- [`BirdAttackDriver.cs`](BirdAttackDriver.cs) · 鸟类攻击驱动器，处理攻击时的头部/颈部动画。
- [`BirdDeathDriver.cs`](BirdDeathDriver.cs) · 鸟类死亡驱动器，处理死亡时的侧翻动画。
- [`BirdFlyDriver.cs`](BirdFlyDriver.cs) · 鸟类飞行动画驱动器，处理飞行时的翅膀扇动和腿部收起。
- [`BirdPeckDriver.cs`](BirdPeckDriver.cs) · 鸟类啄食驱动器，处理啄食时的头部/颈部动画。
- [`BirdWalkDriver.cs`](BirdWalkDriver.cs) · 鸟类行走驱动器，处理行走时的腿部摆动和身体晃动。
- [`DeathDriver.cs`](DeathDriver.cs) · 死亡动画驱动器，默认作用于根骨骼产生全身倒下效果 变换顺序，抬高 -> 旋转 -> 下沉 这样可以避免身体边缘在侧翻时陷入地面。
- [`ExpressionDriver.cs`](ExpressionDriver.cs) · 表达式驱动器 使用 NCalc 表达式计算骨骼变换。
- [`FishAttackDriver.cs`](FishAttackDriver.cs) · 鱼类攻击驱动器，处理咬合动画。
- [`FishDeathDriver.cs`](FishDeathDriver.cs) · 鱼类死亡驱动器，处理死亡时的身体翻转动画。
- [`FishSwimDriver.cs`](FishSwimDriver.cs) · 鱼类游泳驱动器，处理游泳时的尾巴摆动动画。
- [`FlightlessBirdAttackDriver.cs`](FlightlessBirdAttackDriver.cs) · 不能飞的鸟类攻击驱动器。
- [`FlightlessBirdDeathDriver.cs`](FlightlessBirdDeathDriver.cs) · 不能飞的鸟类死亡驱动器，处理死亡时的侧翻动画。
- [`FlightlessBirdFeedDriver.cs`](FlightlessBirdFeedDriver.cs) · 不能飞的鸟类进食驱动器，处理进食时的头部动画。
- [`FlightlessBirdWalkDriver.cs`](FlightlessBirdWalkDriver.cs) · 不能飞的鸟类行走驱动器，处理行走时的腿部摆动、身体晃动和头部摆动。
- [`FourLeggedAttackDriver.cs`](FourLeggedAttackDriver.cs) · 四足攻击驱动器，处理攻击（顶撞）动画。
- [`FourLeggedDeathDriver.cs`](FourLeggedDeathDriver.cs) · 四足死亡驱动器，处理完整的死亡动画（全身倒下 + 头部下垂）。
- [`FourLeggedFeedDriver.cs`](FourLeggedFeedDriver.cs) · 四足进食驱动器，处理进食时的头部动画。
- [`FourLeggedWalkDriver.cs`](FourLeggedWalkDriver.cs) · 四足行走驱动器，处理行走动画（Body + Legs + Head 摆动） 驱动器自己管理相位，根据 Speed 和 DeltaTime 计算 MovementPhase。
- [`HumanAimDriver.cs`](HumanAimDriver.cs) · 人类瞄准驱动器，处理瞄准时手臂抬起动画。
- [`HumanAttackDriver.cs`](HumanAttackDriver.cs) · 人类攻击驱动器，处理左右手交替出拳动画。
- [`HumanDeathDriver.cs`](HumanDeathDriver.cs) · 人类死亡/躺下驱动器，处理死亡动画和躺下动画。
- [`HumanMineDriver.cs`](HumanMineDriver.cs) · 人类挖掘驱动器，处理挖掘方块时的手部动画。
- [`HumanRideDriver.cs`](HumanRideDriver.cs) · 人类骑乘驱动器，处理骑乘和划船动画。
- [`HumanWalkDriver.cs`](HumanWalkDriver.cs) · 人类行走驱动器，处理行走时的腿部摆动、手部摆动、身体晃动和头部追踪。
- [`LookAtDriver.cs`](LookAtDriver.cs) · 按时间采样`LookAt`的动画姿态。主要入口包括 `SampleTransforms`、`CreateRotationForAxis`。
