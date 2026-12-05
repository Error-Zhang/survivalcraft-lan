# 电路信号源

产生来自电池、开关、传感器、靶子或时钟的输入信号。

## 文件说明

- [`BatteryElectricElement.cs`](BatteryElectricElement.cs) · 实现电池在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`、`OnNeighborBlockChanged`。
- [`ButtonElectricElement.cs`](ButtonElectricElement.cs) · 实现按钮在电路仿真中的输入、输出及状态。主要入口包括 `Press`、`GetOutputVoltage`、`OnInteract`。
- [`HygrometerElectricElement.cs`](HygrometerElectricElement.cs) · 实现湿度计在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`MotionDetectorElectricElement.cs`](MotionDetectorElectricElement.cs) · 实现运动传感器在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`、`CalculateMotionVoltage`、`TestPoint`。
- [`PhotodiodeElectricElement.cs`](PhotodiodeElectricElement.cs) · 实现光电二极管在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`、`CalculateVoltage`。
- [`PressurePlateElectricElement.cs`](PressurePlateElectricElement.cs) · 实现压力板在电路仿真中的输入、输出及状态。主要入口包括 `Press`、`GetOutputVoltage`、`OnCollide`。
- [`RealTimeClockElectricElement.cs`](RealTimeClockElectricElement.cs) · 实现实时时钟在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`、`GetClockValue`。
- [`SwitchElectricElement.cs`](SwitchElectricElement.cs) · 实现开关在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`、`OnInteract`。
- [`TargetElectricElement.cs`](TargetElectricElement.cs) · 实现`Target`在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`、`OnHitByProjectile`。
- [`ThermometerElectricElement.cs`](ThermometerElectricElement.cs) · 实现温度计在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
