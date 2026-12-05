# 逻辑与信号处理

实现逻辑门、计数器、存储器、延时电路、数模转换和真值表。

## 文件说明

- [`AdjustableDelayGateElectricElement.cs`](AdjustableDelayGateElectricElement.cs) · 实现可调延时门在电路仿真中的输入、输出及状态。
- [`AnalogToDigitalConverterElectricElement.cs`](AnalogToDigitalConverterElectricElement.cs) · 实现模数转换器在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`AndGateElectricElement.cs`](AndGateElectricElement.cs) · 实现与门在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`BaseDelayGateElectricElement.cs`](BaseDelayGateElectricElement.cs) · 实现延时门基础实现在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`CounterElectricElement.cs`](CounterElectricElement.cs) · 实现计数器在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`DelayGateElectricElement.cs`](DelayGateElectricElement.cs) · 实现`Delay` 门在电路仿真中的输入、输出及状态。主要入口包括 `CountDelayPredecessors`。
- [`DigitalToAnalogConverterElectricElement.cs`](DigitalToAnalogConverterElectricElement.cs) · 实现数模转换器在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`MemoryBankElectricElement.cs`](MemoryBankElectricElement.cs) · 实现存储器在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`NandGateElectricElement.cs`](NandGateElectricElement.cs) · 实现与非门在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`NorGateElectricElement.cs`](NorGateElectricElement.cs) · 实现或非门在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`NotGateElectricElement.cs`](NotGateElectricElement.cs) · 实现非门在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`OrGateElectricElement.cs`](OrGateElectricElement.cs) · 实现或门在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`RandomGeneratorElectricElement.cs`](RandomGeneratorElectricElement.cs) · 实现随机信号发生器在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`、`GetRandomVoltage`。
- [`SRLatchElectricElement.cs`](SRLatchElectricElement.cs) · 实现SR 锁存器在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`TruthTableCircuitElectricElement.cs`](TruthTableCircuitElectricElement.cs) · 实现真值表电路在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
- [`XorGateElectricElement.cs`](XorGateElectricElement.cs) · 实现异或门在电路仿真中的输入、输出及状态。主要入口包括 `GetOutputVoltage`。
