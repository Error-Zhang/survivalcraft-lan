# 寻路算法

提供 A* 搜索的世界与存储接口、路径结果及调试绘制。

## 文件说明

- [`AStar.cs`](AStar.cs) · 执行可参数化的 A* 路径搜索。
- [`IAStarStorage.cs`](IAStarStorage.cs) · 约定 A* 搜索对访问记录的存取方式。
- [`IAStarWorld.cs`](IAStarWorld.cs) · 约定 A* 搜索获取邻点及移动成本的接口。
- [`PathRenderer.cs`](PathRenderer.cs) · 绘制调试路径及其节点。
- [`PathfindingResult.cs`](PathfindingResult.cs) · 保存寻路产生的路径以及搜索结果状态。
