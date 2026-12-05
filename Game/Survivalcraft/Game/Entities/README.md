# 实体引用和运行接口

提供实体引用及其文本转换，以及绘制、更新、噪声监听和碰撞体射线命中类型。

## 文件说明

- [`BodyRaycastResult.cs`](BodyRaycastResult.cs) · 封装返回的身体 `Raycast`结果。主要入口包括 `HitPoint`。
- [`EntityReference.cs`](EntityReference.cs) · 用实体 ID 或名称表达可解析的实体引用。
- [`EntityReferenceHumanReadableConverter.cs`](EntityReferenceHumanReadableConverter.cs) · 在实体引用与可读的配置或存档文本之间转换。
- [`IDrawable.cs`](IDrawable.cs) · 定义世界对象参与绘制的接口及绘制顺序信息。
- [`INoiseListener.cs`](INoiseListener.cs) · 声明实体接收世界噪声事件的回调。
- [`IUpdateable.cs`](IUpdateable.cs) · 约定世界对象的逐帧更新操作和更新顺序。
- [`UpdateOrder.cs`](UpdateOrder.cs) · 定义更新可用的顺序，包括 `Reset`、`SubsystemPlayers`、`Input`、`Default`、`Locomotion`、`Body`。
