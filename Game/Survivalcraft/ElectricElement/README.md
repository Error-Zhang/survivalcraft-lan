# 电路元件

定义电路仿真的基础元件、方块挂载方式、旋转以及导线连通域。

## 文件说明

- [`ElectricElement.cs`](ElectricElement.cs) · 定义电路元件所属的方块面、连接关系和仿真接口。
- [`MountedElectricElement.cs`](MountedElectricElement.cs) · 为挂载在方块表面的元件提供共用行为。
- [`RotateableElectricElement.cs`](RotateableElectricElement.cs) · 为可旋转电路元件提供安装朝向和接线逻辑。
- [`WireDomainElectricElement.cs`](WireDomainElectricElement.cs) · 将相互连通的导线作为电路仿真的信号传播单元。

## 相关入口

- [元件基类](ElectricElement.cs)
- [电路仿真](../Subsystem/SubsystemElectricity.cs)

## 子目录

- [`Actuators/`](Actuators/README.md) · 电路执行元件
- [`Furniture/`](Furniture/) · 家具电路元件
- [`Inputs/`](Inputs/README.md) · 电路信号源
- [`Lighting/`](Lighting/README.md) · 电路照明和显示
- [`Logic/`](Logic/README.md) · 逻辑与信号处理
