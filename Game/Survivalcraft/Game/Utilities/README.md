# 通用工具

包含集合、字符串、矩阵、曲线、区间、缓存、状态机和 ZIP 读写等辅助类型。

## 文件说明

- [`ArrayCache.cs`](ArrayCache.cs) · 缓存`Array`。主要入口包括 `Rent`、`Return`。
- [`CancellableProgress.cs`](CancellableProgress.cs) · 实现可取消进度，提供 `Cancel` 等入口。
- [`CollectionUtils.cs`](CollectionUtils.cs) · 实现集合 `Utils`，提供 `ElementAt`、`RandomShuffle`、`FirstIndex` 等入口。
- [`DataSizeFormatter.cs`](DataSizeFormatter.cs) · 格式化数据 `Size`。主要入口包括 `Format`、`PrepareFormatString`。
- [`EnumUtils.cs`](EnumUtils.cs) · 实现`EnumUtils`，提供 `Query`、`GetEnumName`、`GetEnumNames` 等入口。
- [`FileAlreadyExistsException.cs`](FileAlreadyExistsException.cs) · 标记文件 `AlreadyExists`异常。
- [`FloatCurve.cs`](FloatCurve.cs) · 实现`FloatCurve`，提供 `ConvertToString`、`ConvertFromString`、`Sample` 等入口。
- [`IntervalUtils.cs`](IntervalUtils.cs) · 实现`IntervalUtils`，提供 `Normalize`、`Interval`、`Distance` 等入口。
- [`MatrixUtils.cs`](MatrixUtils.cs) · 实现`MatrixUtils`，提供 `CreateScaleTranslation` 等入口。
- [`Progress.cs`](Progress.cs) · 定义进度。
- [`Random.cs`](Random.cs) · 实现`Random`，提供 `Seed`、`Sign`、`Bool` 等入口。
- [`RunningAverage.cs`](RunningAverage.cs) · 实现`RunningAverage`，提供 `AddSample` 等入口。
- [`Segment2.cs`](Segment2.cs) · 实现`Segment2`，提供 `Distance`、`Intersection`、`NearestPoint` 等入口。
- [`Segment3.cs`](Segment3.cs) · 实现`Segment3`，提供 `Distance`、`NearestPoint` 等入口。
- [`SimplexNoise.cs`](SimplexNoise.cs) · 提供用于地形和气候分布等用途的单纯形噪声。
- [`SortedMultiCollection.cs`](SortedMultiCollection.cs) · 实现`SortedMulti` 集合，提供 `MoveNext`、`AddRange`、`ContainsKey` 等入口。
- [`StateMachine.cs`](StateMachine.cs) · 定义状态进入、更新和退出回调并管理状态切换。
- [`StringUtils.cs`](StringUtils.cs) · 实现字符串 `Utils`，提供 `Compare`、`CalculateNumberLength`、`AppendNumber` 等入口。
- [`ZipArchive.cs`](ZipArchive.cs) · 实现`ZipArchive`，提供 `Open`、`AddStream`、`Close` 等入口。
- [`ZipArchiveEntry.cs`](ZipArchiveEntry.cs) · 表示`ZipArchive`条目。
