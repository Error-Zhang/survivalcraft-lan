# 方块类型

定义方块基类、属性、碰撞、耐久和食物相关共用逻辑。具体类型按用途放在子目录。

## 文件说明

- [`Block.cs`](Block.cs) · 实现方块，提供 `GetFirstPersonOffset`、`GetFirstPersonRotation`、`GetInHandScale` 等入口。
- [`BlockCollision.cs`](BlockCollision.cs) · 提供方块碰撞范围相关的通用逻辑。
- [`BlockDamageLayout.cs`](BlockDamageLayout.cs) · 定义方块值中表示物品损耗的位布局。
- [`BlockDurability.cs`](BlockDurability.cs) · 判断并更新有耐久度的方块物品的损耗状态。
- [`FoodDefinitionProvider.cs`](Food/FoodDefinitionProvider.cs) · 提供方块食物定义和自定义食用入口。
- [`BlockProperties.cs`](BlockProperties.cs) · 聚合方块的配置属性，供加载器和运行时实例共用。
- [`BlockTextureSlots.cs`](BlockTextureSlots.cs) · 管理方块使用的纹理槽位数据。

## 相关入口

- [方块基类](Block.cs)
- [方块配置](../Content/Config/Blocks/README.md)

## 子目录

- [`Capabilities/`](Capabilities/README.md) · 方块能力接口
- [`Clothes/`](Clothes/) · 衣物方块
- [`Construction/`](Construction/README.md) · 建筑方块
- [`Electrics/`](Electrics/README.md) · 电路方块
- [`Fireworks/`](Fireworks/) · 烟花物品
- [`Food/`](Food/README.md) · 食物方块
- [`Geometry/`](Geometry/README.md) · 方块几何
- [`Items/`](Items/README.md) · 专用物品和方块
- [`Minerals/`](Minerals/) · 矿物物品
- [`Moving/`](Moving/) · 移动方块
- [`Plants/`](Plants/README.md) · 植物方块
- [`SpawnerEggs/`](SpawnerEggs/) · 刷怪蛋
- [`Terrain/`](Terrain/README.md) · 基础地形方块
- [`Tools/`](Tools/README.md) · 工具物品
- [`Weapons/`](Weapons/README.md) · 武器和弹药
