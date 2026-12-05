# 电路连接和存储数据

描述电路端口、连接路径、存储器、真值表和活塞模式。

## 文件说明

- [`ElectricConnection.cs`](ElectricConnection.cs) · 定义`Electric` 连接。
- [`ElectricConnectionPath.cs`](ElectricConnectionPath.cs) · 定义`Electric` 连接路径。
- [`ElectricConnectorDirection.cs`](ElectricConnectorDirection.cs) · 定义`Electric` 接线端可用的方向，包括 `Top`、`Left`、`Bottom`、`Right`、`In`。
- [`ElectricConnectorType.cs`](ElectricConnectorType.cs) · 定义`Electric` 接线端可用的枚举选项，包括 `Input`、`Output`、`InputOutput`。
- [`MemoryBankData.cs`](MemoryBankData.cs) · 保存存储器数据。主要入口包括 `Copy`、`LoadString`、`SaveString`。
- [`PistonMode.cs`](PistonMode.cs) · 定义活塞可用的模式，包括 `Pushing`、`Pulling`、`StrictPulling`。
- [`TruthTableData.cs`](TruthTableData.cs) · 保存`Truth` 表格数据。主要入口包括 `Copy`、`LoadString`、`LoadBinaryString`。

## 相关入口

- [电路元件](../../ElectricElement/README.md)
