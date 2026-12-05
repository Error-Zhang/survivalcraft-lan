# 绘制辅助类型

包含模型与天空着色器、实例数据、图集与子纹理，以及共享绘制接口。

## 文件说明

- [`BevelledShapeRenderer.cs`](BevelledShapeRenderer.cs) · 绘制斜面 `Shape`。主要入口包括 `QueueShape`、`QueueShapeShadow`、`QueueQuad`。
- [`ICustomModelRenderer.cs`](ICustomModelRenderer.cs) · 自定义模型渲染器接口 模组实现此接口以提供自定义渲染（如 PBR） 每个模型按 mesh part 独立分类到不同渲染队列。
- [`ICustomModelWidgetRenderer.cs`](ICustomModelWidgetRenderer.cs) · 绘制`ICustom` 模型控件。
- [`InstancedModelData.cs`](InstancedModelData.cs) · 保存`Instanced` 模型数据。
- [`ModelRenderingMode.cs`](ModelRenderingMode.cs) · 定义模型 `Rendering`可用的模式，包括 `Solid`、`AlphaThreshold`、`TransparentBeforeWater`、`TransparentAfterWater`。
- [`ModelShader.cs`](ModelShader.cs) · 实现模型着色器，提供 `SetParameter`、`PrepareForDrawingOverride`、`PrepareShaderMacros` 等入口。
- [`ShaderCodeManager.cs`](ShaderCodeManager.cs) · 管理着色器 `Code`。主要入口包括 `GetFast`、`GetExternal`、`GetIncludeText`。
- [`SkyPrimitiveRender.cs`](SkyPrimitiveRender.cs) · 实现天空 `Primitive` 绘制，提供 `Textured_FlushWithCurrentStateAndShader`、`Flush` 等入口。
- [`SkyRenderingMode.cs`](SkyRenderingMode.cs) · 定义天空 `Rendering`可用的模式，包括 `Full`、`NoClouds`、`Disabled`。
- [`SkyShader.cs`](SkyShader.cs) · 实现天空着色器，提供 `SetParameter`、`PrepareForDrawingOverride`、`PrepareShaderMacros` 等入口。
- [`Subtexture.cs`](Subtexture.cs) · 定义子纹理。
- [`TextureAtlas.cs`](TextureAtlas.cs) · 实现纹理图集，提供 `ContainsTexture`、`GetTextureCoordinates` 等入口。
- [`TextureAtlasManager.cs`](TextureAtlasManager.cs) · 管理纹理图集。主要入口包括 `LoadAtlases`、`GetSubtexture`、`LoadTextureAtlas`。
