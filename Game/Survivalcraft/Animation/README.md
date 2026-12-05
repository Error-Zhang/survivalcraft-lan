# 生物动画

注册模型动画驱动并加载内置动画资源。动画模板和可调参数见配置目录。

## 文件说明

- [`AnimationDriverRegistration.cs`](AnimationDriverRegistration.cs) · 动画驱动器注册 在游戏启动时注册所有内置驱动器类型。
- [`AnimationResources.cs`](AnimationResources.cs) · 实现动画 `Resources`，提供 `Contains` 等入口。
- [`JsonInheritanceException.cs`](JsonInheritanceException.cs) · 标记JSON `Inheritance`异常。主要入口包括 `GetObjectData`。

## 相关入口

- [驱动注册](AnimationDriverRegistration.cs)
- [动画配置](../Content/Config/Animations/README.md)

## 子目录

- [`Drivers/`](Drivers/README.md) · 动画驱动
