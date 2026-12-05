# 粒子特效

包含粒子系统基础类型及火焰、烟雾、弹道、碎屑和天气特效实现。

## 文件说明

- [`BlockDebrisParticleSystem.cs`](BlockDebrisParticleSystem.cs) · 生成并更新方块碎屑粒子特效。主要入口包括 `SetBlockDebrisParticle`。
- [`BurntDebrisParticleSystem.cs`](BurntDebrisParticleSystem.cs) · 生成并更新燃烧残渣粒子特效。
- [`ExplosionParticleSystem.cs`](ExplosionParticleSystem.cs) · 生成并更新爆炸粒子特效。主要入口包括 `SetExplosionCell`。
- [`FireParticleSystem.cs`](FireParticleSystem.cs) · 生成并更新火焰粒子特效。
- [`FireworksParticleSystem.cs`](FireworksParticleSystem.cs) · 生成并更新烟花粒子特效。
- [`FireworksTrailParticleSystem.cs`](FireworksTrailParticleSystem.cs) · 生成并更新烟花尾迹粒子特效。
- [`FuseParticleSystem.cs`](FuseParticleSystem.cs) · 生成并更新引信火花粒子特效。
- [`GlowPoint.cs`](GlowPoint.cs) · 保存发光点的位置、大小及颜色等绘制数据。
- [`GlowPointType.cs`](GlowPointType.cs) · 定义光效 `Point`可用的枚举选项，包括 `Round`、`Square`、`HorizontalRectangle`、`VerticalRectangle`。
- [`GunSmokeParticleSystem.cs`](GunSmokeParticleSystem.cs) · 生成并更新枪口烟雾粒子特效。
- [`HitValueParticleSystem.cs`](HitValueParticleSystem.cs) · 生成并更新伤害数值粒子特效。
- [`ITrailParticleSystem.cs`](ITrailParticleSystem.cs) · 约定轨迹粒子系统如何接收发射位置和结束状态。
- [`KillParticleSystem.cs`](KillParticleSystem.cs) · 生成并更新`Kill`粒子特效。
- [`LeavesParticleSystem.cs`](LeavesParticleSystem.cs) · 生成并更新树叶粒子特效。
- [`MagmaSplashParticleSystem.cs`](MagmaSplashParticleSystem.cs) · 生成并更新岩浆飞溅粒子特效。
- [`OnFireParticleSystem.cs`](OnFireParticleSystem.cs) · 生成并更新着火粒子特效。
- [`PaintParticleSystem.cs`](PaintParticleSystem.cs) · 生成并更新染色粒子特效。
- [`Particle.cs`](Particle.cs) · 定义单个粒子的基础状态。
- [`ParticleBillboardingMode.cs`](ParticleBillboardingMode.cs) · 定义`ParticleBillboarding`可用的模式，包括 `Camera`、`Vertical`、`Horizontal`、`None`。
- [`ParticleSystem.cs`](ParticleSystem.cs) · 提供基于粒子类型的通用模拟和绘制实现。
- [`ParticleSystemBase.cs`](ParticleSystemBase.cs) · 约定粒子系统的模拟、绘制和移除行为。
- [`PrecipitationShaftParticleSystem.cs`](PrecipitationShaftParticleSystem.cs) · 生成并更新降水柱粒子特效。主要入口包括 `GetBatchDemands`、`RaycastParticle`。
- [`PukeParticleSystem.cs`](PukeParticleSystem.cs) · 生成并更新呕吐粒子特效。
- [`RainSplashParticleSystem.cs`](RainSplashParticleSystem.cs) · 生成并更新雨滴飞溅粒子特效。主要入口包括 `AddSplash`。
- [`ShapeshiftParticleSystem.cs`](ShapeshiftParticleSystem.cs) · 生成并更新生物变形粒子特效。
- [`SmokeTrailParticleSystem.cs`](SmokeTrailParticleSystem.cs) · 生成并更新烟雾尾迹粒子特效。
- [`SnowSplashParticleSystem.cs`](SnowSplashParticleSystem.cs) · 生成并更新雪花飞溅粒子特效。主要入口包括 `AddSplash`。
- [`SoundParticleSystem.cs`](SoundParticleSystem.cs) · 生成并更新`Sound`粒子特效。主要入口包括 `AddNote`。
- [`WaterSplashParticleSystem.cs`](WaterSplashParticleSystem.cs) · 生成并更新水花粒子特效。主要入口包括 `TryBeginInstantiation`。
- [`WhalePlumeParticleSystem.cs`](WhalePlumeParticleSystem.cs) · 生成并更新鲸类喷水粒子特效。
