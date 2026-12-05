# 实体模型

管理生物、玩家、衣物、一人称及 VR 手部模型，并接入动画与附加绘制。

## 文件说明

- [`ComponentAnimationParticipant.cs`](ComponentAnimationParticipant.cs) · 提供动画参与者组件，由实体加载和运行。主要入口包括 `ShouldApplyTo`、`OnControllerCreated`、`SyncAnimationParameters`。
- [`ComponentBirdModel.cs`](ComponentBirdModel.cs) · 提供鸟类模型组件，挂载模板为 `BirdModel`。主要入口包括 `SyncAnimationParameters`、`AnimateCreature`、`SetModel`。
- [`ComponentCreatureModel.cs`](ComponentCreatureModel.cs) · 提供生物模型组件，由实体加载和运行。主要入口包括 `Animate`、`AnimateCreature`、`HandleAnimationEvent`。
- [`ComponentFirstPersonModel.cs`](ComponentFirstPersonModel.cs) · 提供第一人称模型组件，挂载模板为 `FirstPersonModel`。
- [`ComponentFishModel.cs`](ComponentFishModel.cs) · 提供鱼类模型组件，挂载模板为 `FishModel`。主要入口包括 `SyncAnimationParameters`、`AnimateCreature`、`SetModel`。
- [`ComponentFlightlessBirdModel.cs`](ComponentFlightlessBirdModel.cs) · 提供不会飞的鸟类模型组件，挂载模板为 `FlightlessBirdModel`。主要入口包括 `SyncAnimationParameters`、`AnimateCreature`、`SetModel`。
- [`ComponentFourLeggedModel.cs`](ComponentFourLeggedModel.cs) · 提供四足动物模型组件，挂载模板为 `FourLeggedModel`。主要入口包括 `SyncAnimationParameters`、`AnimateCreature`、`SetModel`。
- [`ComponentGlowingEyes.cs`](ComponentGlowingEyes.cs) · 提供发光眼睛组件，挂载模板为 `GlowingEyes`。主要入口包括 `OnEntityAdded`、`OnEntityRemoved`。
- [`ComponentHumanModel.cs`](ComponentHumanModel.cs) · 提供人物模型组件，挂载模板为 `HumanModel`。主要入口包括 `SyncAnimationParameters`、`AnimateCreature`、`AnimateCreatureFallback`。
- [`ComponentModel.cs`](ComponentModel.cs) · 提供实体模型、骨骼和绘制状态的基础组件。
- [`ComponentOuterClothingModel.cs`](ComponentOuterClothingModel.cs) · 提供外层衣物模型组件，挂载模板为 `OuterClothingModel`。主要入口包括 `Animate`、`SetModel`。
- [`ComponentSimpleModel.cs`](ComponentSimpleModel.cs) · 提供简单模型组件，挂载模板为 `SimpleModel`。主要入口包括 `Animate`。
- [`ComponentVrHandsModel.cs`](ComponentVrHandsModel.cs) · 提供VR 手部模型组件，挂载模板为 `VrHandsModel`。
