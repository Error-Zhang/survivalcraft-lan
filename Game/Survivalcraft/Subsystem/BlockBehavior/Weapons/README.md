# 武器物品行为

处理武器装填、瞄准、投掷及弹药和爆炸物的触发。

## 文件说明

- [`SubsystemArrowBlockBehavior.cs`](SubsystemArrowBlockBehavior.cs) · 处理箭射出后与世界相撞的行为。
- [`SubsystemBombBlockBehavior.cs`](SubsystemBombBlockBehavior.cs) · 跟踪已经投出的炸弹并处理其后续引爆。
- [`SubsystemBowBlockBehavior.cs`](SubsystemBowBlockBehavior.cs) · 处理弓的装填、瞄准、拉弦和射出箭矢。
- [`SubsystemBulletBlockBehavior.cs`](SubsystemBulletBlockBehavior.cs) · 处理火枪子弹命中目标时的行为。
- [`SubsystemCrossbowBlockBehavior.cs`](SubsystemCrossbowBlockBehavior.cs) · 处理弩的装填、瞄准和射击。
- [`SubsystemExplosivesBlockBehavior.cs`](SubsystemExplosivesBlockBehavior.cs) · 跟踪已点燃的爆炸物及其引信，按世界更新触发爆炸。
- [`SubsystemImpactExplosivesBlockBehavior.cs`](SubsystemImpactExplosivesBlockBehavior.cs) · 处理碰撞引爆物的放置、更新或玩家交互等方块事件。主要入口包括 `OnHitAsProjectile`。
- [`SubsystemMusketBlockBehavior.cs`](SubsystemMusketBlockBehavior.cs) · 处理火枪的放置、更新或玩家交互等方块事件。主要入口包括 `OnEditInventoryItem`、`OnAim`、`GetProcessInventoryItemCapacity`。
- [`SubsystemThrowableBlockBehavior.cs`](SubsystemThrowableBlockBehavior.cs) · 处理可投掷物品的放置、更新或玩家交互等方块事件。主要入口包括 `OnAim`。
