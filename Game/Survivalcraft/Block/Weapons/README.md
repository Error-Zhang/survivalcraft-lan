# 武器和弹药

包含弓、弩、火枪、弹药和爆炸物的物品定义。

## 文件说明

- [`ArrowBlock.cs`](ArrowBlock.cs) · 定义箭的方块或物品形态，对应内置资源 ID `arrow`。主要入口包括 `GetDrawDemand`、`GetProjectilePower`、`GetExplosionPressure`。
- [`BombBlock.cs`](BombBlock.cs) · 定义炸弹的方块或物品形态，对应内置资源 ID `bomb`。主要入口包括 `GetDrawDemand`。
- [`BowBlock.cs`](BowBlock.cs) · 定义弓的方块或物品形态，对应内置资源 ID `bow`。主要入口包括 `GetDrawDemand`、`IsSwapAnimationNeeded`、`GetArrowType`。
- [`BulletBlock.cs`](BulletBlock.cs) · 定义子弹的方块或物品形态，对应内置资源 ID `bullet`。主要入口包括 `GetProjectilePower`、`GetExplosionPressure`、`GetBulletType`。
- [`CrossbowBlock.cs`](CrossbowBlock.cs) · 定义弩的方块或物品形态，对应内置资源 ID `crossbow`。主要入口包括 `GetDrawDemand`、`IsSwapAnimationNeeded`、`GetArrowType`。
- [`GunpowderKegBlock.cs`](GunpowderKegBlock.cs) · 定义火药桶的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetDrawDemand`、`CreateElectricElement`、`GetConnectorType`。
- [`IncendiaryBombBlock.cs`](IncendiaryBombBlock.cs) · 定义`Incendiary` 炸弹的方块或物品形态，对应内置资源 ID `incendiary_bomb`。主要入口包括 `GetDrawDemand`。
- [`MusketBlock.cs`](MusketBlock.cs) · 定义火枪的方块或物品形态，对应内置资源 ID `musket`。主要入口包括 `GetDrawDemand`、`IsSwapAnimationNeeded`、`GetLoadState`。
- [`SpearBlock.cs`](SpearBlock.cs) · 定义矛的方块或物品形态。主要入口包括 `SpearBlock`。
- [`StoneClubBlock.cs`](StoneClubBlock.cs) · 定义石棍棒的方块或物品形态，对应内置资源 ID `stone_club`。主要入口包括 `GetDrawDemand`。
- [`WoodenClubBlock.cs`](WoodenClubBlock.cs) · 定义木质棍棒的方块或物品形态，对应内置资源 ID `wooden_club`。主要入口包括 `GetDrawDemand`。

## 相关入口

- [武器使用行为](../../Subsystem/BlockBehavior/Weapons/README.md)
