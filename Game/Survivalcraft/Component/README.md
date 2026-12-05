# 实体组件

存放可安装到实体上的组件，包括玩家输入、模型、物品栏和生物行为。

## 文件说明

- [`ComponentFrame.cs`](ComponentFrame.cs) · 提供帧组件，挂载模板为 `Frame`。
- [`ComponentName.cs`](ComponentName.cs) · 提供名称组件，挂载模板为 `Name`。
- [`ComponentNoEffect.cs`](ComponentNoEffect.cs) · 提供空效果组件，挂载模板为 `NoEffect`。
- [`ComponentSpawn.cs`](ComponentSpawn.cs) · 提供生成组件，挂载模板为 `Spawn`。主要入口包括 `Despawn`。

## 相关入口

- [组件模板](../Content/Config/Components/README.md)
- [实体模板](../Content/Config/Entities/README.md)

## 子目录

- [`Behavior/`](Behavior/README.md) · 生物行为
- [`BlockEntities/`](BlockEntities/README.md) · 方块实体组件
- [`Creatures/`](Creatures/) · 生物组件
- [`Health/`](Health/README.md) · 健康组件
- [`Intro/`](Intro/) · 开场组件
- [`Inventory/`](Inventory/README.md) · 实体物品栏
- [`Models/`](Models/README.md) · 实体模型
- [`Movement/`](Movement/README.md) · 实体移动
- [`Player/`](Player/README.md) · 玩家组件
