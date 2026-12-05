# 相机

包含视角基类和第一人称、第三人称、环绕、飞行、加载及死亡相机。

## 文件说明

- [`BasePerspectiveCamera.cs`](BasePerspectiveCamera.cs) · 计算基础 `Perspective`视角的相机位置和朝向。主要入口包括 `PrepareForDrawing`、`SetupPerspectiveCamera`、`CalculateBaseProjectionMatrix`。
- [`Camera.cs`](Camera.cs) · 计算视角的相机位置和朝向。主要入口包括 `WorldToScreen`、`ScreenToWorld`、`Activate`。
- [`DeathCamera.cs`](DeathCamera.cs) · 计算死亡视角的相机位置和朝向。主要入口包括 `Activate`、`FindBestCameraPosition`。
- [`DebugCamera.cs`](DebugCamera.cs) · 计算调试视角的相机位置和朝向。主要入口包括 `Activate`。
- [`FixedCamera.cs`](FixedCamera.cs) · 计算固定视角的相机位置和朝向。主要入口包括 `Activate`。
- [`FlyCamera.cs`](FlyCamera.cs) · 计算自由飞行视角的相机位置和朝向。主要入口包括 `Activate`。
- [`FppCamera.cs`](FppCamera.cs) · 计算第一人称视角的相机位置和朝向。主要入口包括 `Activate`、`ApplyHammerSwingForDrawing`、`RestoreAfterHammerSwing`。
- [`IntroCamera.cs`](IntroCamera.cs) · 计算开场视角的相机位置和朝向。主要入口包括 `Activate`。
- [`LoadingCamera.cs`](LoadingCamera.cs) · 计算加载视角的相机位置和朝向。主要入口包括 `Activate`。
- [`OrbitCamera.cs`](OrbitCamera.cs) · 计算环绕视角的相机位置和朝向。主要入口包括 `Activate`、`ResetVrView`。
- [`RandomJumpCamera.cs`](RandomJumpCamera.cs) · 计算随机跳转视角的相机位置和朝向。主要入口包括 `Activate`。
- [`StraightFlightCamera.cs`](StraightFlightCamera.cs) · 计算直线飞行视角的相机位置和朝向。主要入口包括 `Activate`。
- [`TppCamera.cs`](TppCamera.cs) · 计算第三人称视角的相机位置和朝向。主要入口包括 `Activate`、`ResetVrView`。
- [`VrEye.cs`](VrEye.cs) · 定义VR `Eye`可用的枚举选项，包括 `Left`、`Right`。
