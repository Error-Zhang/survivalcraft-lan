# 战斗与伤害

描述攻击、伤害、投射物和铁锤蓄力及眩晕状态。

## 文件说明

- [`AimState.cs`](AimState.cs) · 定义`Aim`可用的状态，包括 `InProgress`、`Cancelled`、`Completed`。
- [`Attackment.cs`](Attackment.cs) · 提供向目标施加攻击效果的基础类型。
- [`HammerAttackment.cs`](HammerAttackment.cs) · 描述铁锤攻击对命中目标施加的效果。
- [`HammerChargeState.cs`](HammerChargeState.cs) · 记录铁锤 `Charge`状态。主要入口包括 `TryStart`、`Matches`、`Elapsed`。
- [`HammerStunVisual.cs`](HammerStunVisual.cs) · 管理铁锤眩晕的可视效果。
- [`IInjurable.cs`](IInjurable.cs) · 约定`Injurable`相关实现可供调用的接口。
- [`Injury.cs`](Injury.cs) · 表达对实体施加的伤害及伤害处理数据。
- [`MeleeAttackment.cs`](MeleeAttackment.cs) · 定义`MeleeAttackment`，基于 `Attackment`。
- [`Projectile.cs`](Projectile.cs) · 保存飞行中投射物的位置、速度、方块值和来源。
- [`ProjectileAttackment.cs`](ProjectileAttackment.cs) · 定义`ProjectileAttackment`，基于 `Attackment`。
- [`ProjectileStoppedAction.cs`](ProjectileStoppedAction.cs) · 定义`ProjectileStopped`可用的枚举选项，包括 `TurnIntoPickable`、`Disappear`、`DoNothing`。
- [`TypedInjury.cs`](TypedInjury.cs) · 定义`TypedInjury`，基于 `Injury`。包含 `AttackInjury`、`FireInjury`、`ExplosionInjury`、`BlockInjury`。
