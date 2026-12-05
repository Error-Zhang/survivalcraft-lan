# 电路方块

实现电路元件的方块外观、连接位置和状态数据。元件的仿真逻辑见电路元件目录。

## 文件说明

- [`AdjustableDelayGateBlock.cs`](AdjustableDelayGateBlock.cs) · 定义可调延时门的方块或物品形态，对应内置资源 ID `adjustable_delay_gate`。主要入口包括 `CreateElectricElement`、`GetConnectorType`、`GetDelay`。
- [`AnalogToDigitalConverterBlock.cs`](AnalogToDigitalConverterBlock.cs) · 定义模数转换器的方块或物品形态，对应内置资源 ID `analog_to_digital_converter`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`AndGateBlock.cs`](AndGateBlock.cs) · 定义与门的方块或物品形态，对应内置资源 ID `and_gate`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`BatteryBlock.cs`](BatteryBlock.cs) · 定义电池的方块或物品形态，对应内置资源 ID `battery`。主要入口包括 `GetDrawDemand`、`CreateElectricElement`、`GetConnectorType`。
- [`ButtonBlock.cs`](ButtonBlock.cs) · 定义按钮的方块或物品形态，对应内置资源 ID `button`。主要入口包括 `GetVoltageLevel`、`SetVoltageLevel`、`GetFace`。
- [`CounterBlock.cs`](CounterBlock.cs) · 定义计数器的方块或物品形态，对应内置资源 ID `counter`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`DelayGateBlock.cs`](DelayGateBlock.cs) · 定义`Delay` 门的方块或物品形态，对应内置资源 ID `delay_gate`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`DetonatorBlock.cs`](DetonatorBlock.cs) · 定义起爆器的方块或物品形态，对应内置资源 ID `detonator`。主要入口包括 `GetFace`、`GetPlacementValue`、`GetDrawDemand`。
- [`DigitalToAnalogConverterBlock.cs`](DigitalToAnalogConverterBlock.cs) · 定义数模转换器的方块或物品形态，对应内置资源 ID `digital_to_analog_converter`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`FourLedBlock.cs`](FourLedBlock.cs) · 定义四位 LED的方块或物品形态，对应内置资源 ID `four_led`。主要入口包括 `GetProceduralCraftingRecipes`、`GetFace`、`GetPlacementValue`。
- [`LedBlock.cs`](LedBlock.cs) · 定义LED 指示灯的方块或物品形态，对应内置资源 ID `led`。主要入口包括 `GetProceduralCraftingRecipes`、`GetFace`、`GetPlacementValue`。
- [`LightbulbBlock.cs`](LightbulbBlock.cs) · 定义`Lightbulb`的方块或物品形态，对应内置资源 ID `lightbulb`。主要入口包括 `GetCategory`、`GetFace`、`GetEmittedLightAmount`。
- [`MemoryBankBlock.cs`](MemoryBankBlock.cs) · 定义存储器的方块或物品形态，对应内置资源 ID `memory_bank`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`MotionDetectorBlock.cs`](MotionDetectorBlock.cs) · 定义运动传感器的方块或物品形态，对应内置资源 ID `motion_detector`。主要入口包括 `GetFace`、`GetPlacementValue`、`GetDrawDemand`。
- [`MountedElectricElementBlock.cs`](MountedElectricElementBlock.cs) · 定义`MountedElectric` 元件的方块或物品形态，沿用 `Block` 的基础实现。主要入口包括 `GetFace`、`CreateElectricElement`、`GetConnectorType`。
- [`MulticoloredLedBlock.cs`](MulticoloredLedBlock.cs) · 定义多色 LED的方块或物品形态，对应内置资源 ID `multicolored_led`。主要入口包括 `GetProceduralCraftingRecipes`、`GetFace`、`GetPlacementValue`。
- [`NandGateBlock.cs`](NandGateBlock.cs) · 定义与非门的方块或物品形态，对应内置资源 ID `nand_gate`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`NorGateBlock.cs`](NorGateBlock.cs) · 定义或非门的方块或物品形态，对应内置资源 ID `nor_gate`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`NotGateBlock.cs`](NotGateBlock.cs) · 定义非门的方块或物品形态，对应内置资源 ID `not_gate`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`OneLedBlock.cs`](OneLedBlock.cs) · 定义单色 LED的方块或物品形态，对应内置资源 ID `one_led`。主要入口包括 `GetProceduralCraftingRecipes`、`GetFace`、`GetPlacementValue`。
- [`OrGateBlock.cs`](OrGateBlock.cs) · 定义或门的方块或物品形态，对应内置资源 ID `or_gate`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`PhotodiodeBlock.cs`](PhotodiodeBlock.cs) · 定义光电二极管的方块或物品形态，对应内置资源 ID `photodiode`。主要入口包括 `GetFace`、`GetPlacementValue`、`GetDrawDemand`。
- [`PistonBlock.cs`](PistonBlock.cs) · 定义活塞的方块或物品形态，对应内置资源 ID `piston`。主要入口包括 `IsCollapseSupportBlock`、`IsFaceNonAttachable`、`GetDrawDemand`。
- [`PistonHeadBlock.cs`](PistonHeadBlock.cs) · 定义活塞 `Head`的方块或物品形态，对应内置资源 ID `piston_head`。主要入口包括 `IsFaceNonAttachable`、`GetShadowStrength`、`GetMode`。
- [`PressurePlateBlock.cs`](PressurePlateBlock.cs) · 定义压力板的方块或物品形态，对应内置资源 ID `pressure_plate`。主要入口包括 `CreateDebrisParticleSystem`、`GetPlacementValue`、`GetDrawDemand`。
- [`RandomGeneratorBlock.cs`](RandomGeneratorBlock.cs) · 定义随机信号发生器的方块或物品形态，对应内置资源 ID `random_generator`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`RealTimeClockBlock.cs`](RealTimeClockBlock.cs) · 定义实时时钟的方块或物品形态，对应内置资源 ID `real_time_clock`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`RotateableMountedElectricElementBlock.cs`](RotateableMountedElectricElementBlock.cs) · 定义`RotateableMountedElectric` 元件的方块或物品形态，沿用 `MountedElectricElementBlock` 的基础实现。主要入口包括 `GetFace`、`GetDrawDemand`、`GetPlacementValue`。
- [`SRLatchBlock.cs`](SRLatchBlock.cs) · 定义SR 锁存器的方块或物品形态，对应内置资源 ID `sr_latch`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`SevenSegmentDisplayBlock.cs`](SevenSegmentDisplayBlock.cs) · 定义七段显示器的方块或物品形态，对应内置资源 ID `seven_segment_display`。主要入口包括 `GetProceduralCraftingRecipes`、`GetFace`、`GetPlacementValue`。
- [`SoundGeneratorBlock.cs`](SoundGeneratorBlock.cs) · 定义发声器的方块或物品形态，对应内置资源 ID `sound_generator`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`SwitchBlock.cs`](SwitchBlock.cs) · 定义开关的方块或物品形态，对应内置资源 ID `switch`。主要入口包括 `GetLeverState`、`SetLeverState`、`GetVoltageLevel`。
- [`TargetBlock.cs`](TargetBlock.cs) · 定义`Target`的方块或物品形态，对应内置资源 ID `target`。主要入口包括 `GetPlacementValue`、`GetMountingFace`、`SetMountingFace`。
- [`TruthTableCircuitBlock.cs`](TruthTableCircuitBlock.cs) · 定义真值表电路的方块或物品形态，对应内置资源 ID `truth_table_circuit`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。
- [`WireBlock.cs`](WireBlock.cs) · 定义导线的方块或物品形态，对应内置资源 ID `wire`。主要入口包括 `CreateElectricElement`、`GetConnectorType`、`GetConnectionMask`。
- [`WireThroughBlock.cs`](WireThroughBlock.cs) · 定义可穿线方块的方块或物品形态，沿用 `CubeBlock` 的基础实现。主要入口包括 `WireThroughBlock`、`CreateElectricElement`、`GetConnectorType`。
- [`XorGateBlock.cs`](XorGateBlock.cs) · 定义异或门的方块或物品形态，对应内置资源 ID `xor_gate`。主要入口包括 `CreateElectricElement`、`GetConnectorType`。

## 相关入口

- [电路元件](../../ElectricElement/README.md)
