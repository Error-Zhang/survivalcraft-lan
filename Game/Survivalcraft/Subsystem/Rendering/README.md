# 世界渲染子系统

协调绘制、天空、动态纹理、粒子、光点、模型及影子。

## 文件说明

- [`SubsystemAnimatedTextures.cs`](SubsystemAnimatedTextures.cs) · 负责世界内的动态贴图，子系统模板为 `AnimatedTextures`。主要入口包括 `Display_DeviceReset`、`AnimateWaterBlocksTexture`、`AnimateMagmaBlocksTexture`。
- [`SubsystemDrawing.cs`](SubsystemDrawing.cs) · 负责世界内的绘制，子系统模板为 `Drawing`。主要入口包括 `AddDrawable`、`RemoveDrawable`、`OnEntityAdded`。
- [`SubsystemGlow.cs`](SubsystemGlow.cs) · 负责世界内的光效，子系统模板为 `Glow`。主要入口包括 `AddGlowPoint`、`RemoveGlowPoint`。
- [`SubsystemModelsRenderer.cs`](SubsystemModelsRenderer.cs) · 负责世界内的实体模型渲染，子系统模板为 `ModelsRenderer`。主要入口包括 `CompareTo`、`OnEntityAdded`、`OnEntityRemoved`。
- [`SubsystemParticles.cs`](SubsystemParticles.cs) · 负责世界内的粒子，子系统模板为 `Particles`。主要入口包括 `AddParticleSystem`、`RemoveParticleSystem`、`ContainsParticleSystem`。
- [`SubsystemShadows.cs`](SubsystemShadows.cs) · 负责世界内的`Shadows`，子系统模板为 `Shadows`。主要入口包括 `QueueShadow`、`DrawShadowOverQuad`、`CalculateShadowTextureCoordinate`。
- [`SubsystemSky.cs`](SubsystemSky.cs) · 负责世界内的天空，子系统模板为 `Sky`。主要入口包括 `MakeLightningStrike`、`InitializeCalculation`、`Display_DeviceReset`。
