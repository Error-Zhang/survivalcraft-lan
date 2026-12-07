# 地形系统技术文档

本文档详细讲解 Survivalcraft 地形系统的整体架构、核心机制、数据结构及运行流程。

## 目录

1. [整体架构概览](#1-整体架构概览)
2. [核心数据结构](#2-核心数据结构)
3. [地形更新与生成机制](#3-地形更新与生成机制)
4. [地形编辑机制](#4-地形编辑机制)
5. [地形渲染机制](#5-地形渲染机制)
6. [地形序列化与存储](#6-地形序列化与存储)
7. [核心流程图](#7-核心流程图)
8. [生物群系生成机制](#8-生物群系生成机制)

---

## 1. 整体架构概览

### 1.1 系统架构图

地形系统采用分层架构设计，各模块职责清晰：

```mermaid
graph TB
    subgraph "游戏层"
        ST[SubsystemTerrain<br/>地形子系统入口]
    end
    
    subgraph "核心管理层"
        TU[TerrainUpdater<br/>更新管理器]
        TR[TerrainRenderer<br/>渲染管理器]
        TS[TerrainStore<br/>序列化器]
    end
    
    subgraph "数据层"
        T[Terrain<br/>地形容器]
        TC[TerrainColumn<br/>XZ 地形列]
        TG[TerrainGeometry<br/>几何数据]
    end

    subgraph "体素引擎层"
        VC[VoxelChunkColumn<br/>分段槽]
        V[VoxelChunk<br/>XYZ 体素区块]
        VS[VoxelSectionStorage<br/>区块与列元数据存储]
    end
    
    subgraph "生成层"
        ITG[ITerrainContentsGenerator<br/>内容生成器接口]
        TG24[StandardTerrainGenerator<br/>标准生成器]
        TGF[FlatTerrainGenerator<br/>平坦生成器]
    end
    
    ST --> TU
    ST --> TR
    ST --> TS
    ST --> T
    ST --> ITG
    
    TU --> TC
    TR --> TG
    TS --> TC
    
    ITG --> TG24
    ITG --> TGF
    
    T --> TC
    TC --> TG
    TC --> VC
    VC --> V
    TS --> VS
```

### 1.2 核心模块职责

| 模块 | 职责 | 关键特性 |
|------|------|----------|
| **SubsystemTerrain** | 地形系统入口，整合所有地形功能 | 实现 `IUpdateable` 和 `IDrawable`，管理射线检测、方块变更通知 |
| **Terrain** | 地形数据容器，管理地形列 | 使用开放寻址索引存储列，提供坐标转换和单元格访问接口 |
| **TerrainColumn** | 地形列，定位三维区块 | 管理同一 XZ 的分段槽和列元数据 |
| **TerrainUpdater** | 地形更新管理器 | 多线程更新，状态机驱动，优先级调度 |
| **TerrainRenderer** | 地形渲染器 | 分 Pass 渲染（不透明/Alpha测试/透明），支持雾效淡入 |
| **TerrainStore** | 地形存档适配 | 按 XYZ 读写独立区块，列元数据单独存储 |
| **ITerrainContentsGenerator** | 地形环境查询 | 出生点、海岸、气候和地形高度 |
| **IColumnTerrainContentsGenerator** | 整列地形生成 | 四阶段生成，支持跨分段自然特征 |
| **ISectionTerrainContentsGenerator** | 独立分段生成 | 按玩家高度生成请求的分段 |

### 1.3 地形列状态机

`TerrainUpdater` 先推进地形内容，再处理光照和网格。分段是否驻留另有掩码记录。 [内容阶段](../Game/Survivalcraft/Game/Terrain/Streaming/TerrainUpdater.Generation.cs)

```mermaid
stateDiagram-v2
    [*] --> NotLoaded: 分配新列
    
    NotLoaded --> InvalidContents1: 整列生成器首次准备
    NotLoaded --> InvalidLight: 本地分段加载或生成完成
    NotLoaded --> InvalidVertices1: 客户端收齐请求分段
    
    InvalidContents1 --> InvalidContents2: Pass1 完成
    InvalidContents2 --> InvalidContents3: Pass2 完成
    InvalidContents3 --> InvalidContents4: Pass3 完成
    InvalidContents4 --> InvalidLight: Pass4 完成并恢复存档编辑
    
    InvalidLight --> InvalidPropagatedLight: 阳光计算完成
    InvalidPropagatedLight --> InvalidVertices1: 光源传播完成
    
    InvalidVertices1 --> InvalidVertices2: 顶点生成 Pass1
    InvalidVertices2 --> Valid: 顶点生成 Pass2
    
    Valid --> InvalidLight: 方块变更/天空亮度变化
    Valid --> InvalidVertices1: 季节变化/亮度设置变化
    Valid --> NotLoaded: 驻留请求变化时重新载入分段
    Valid --> [*]: 远离更新范围后释放列
```

**状态说明**：

| 状态 | 含义 | 触发条件 |
|------|------|----------|
| `NotLoaded` | 等待加载 | 列刚分配，或驻留请求发生变化 |
| `InvalidContents1-4` | 内容无效（四阶段） | 需要生成地形内容 |
| `InvalidLight` | 光照无效 | 需要重新计算阳光和高度 |
| `InvalidPropagatedLight` | 传播光照无效 | 需要传播光源 |
| `InvalidVertices1-2` | 顶点无效 | 需要重新生成渲染网格 |
| `Valid` | 完全有效 | 可以正常渲染 |

---

## 2. 核心数据结构

### 2.1 Terrain 与 TerrainColumn

`Terrain` 用 `VoxelColumnIndex<TerrainColumn>` 按 XZ 查找游戏地形列。`TerrainColumn` 通过 `VoxelChunkColumn` 管理 Y=0–255 范围内的 16 个区块槽，同时保留气候、高度、流送和渲染状态。体素区块以 XYZ 为坐标，大小为 16×16×16。各轴算术右移 4 位得到区块坐标，低 4 位给出区块内坐标，负坐标同样适用。 [Terrain](../Game/Survivalcraft/Game/Terrain/Terrain.cs#L38) · [VoxelChunkColumn](../Engine/Voxels/Chunks/VoxelChunkColumn.cs) · [坐标转换](../Engine/Voxels/Chunks/VoxelChunk.cs#L49)

`GetColumnAtCell(x, z)` 查询列，`GetVoxelChunkAtCell(x, y, z)` 查询已分配的内存区块对象。后者可以返回 `null`，包括未驻留和以空槽表示的已加载空气。游戏需要用流送就绪接口区分两种情况。独立的 `VoxelWorld` 按 `Point3` 管理区块，其 `TryGetChunk` 和 `TryGetCell` 能区分未驻留与已加载空气。 [游戏地形查询](../Game/Survivalcraft/Game/Terrain/Terrain.cs#L122) · [VoxelWorld](../Engine/Voxels/World/VoxelWorld.cs#L18)

### 2.2 列元数据

每个 XZ 柱内位置用一个 32 位 `int` 保存环境信息。

| 31–24 | 23–16 | 15–12 | 11–8 | 7–0 |
| --- | --- | --- | --- | --- |
| 天光边界 | 最低透光点 | 湿度 | 温度 | 最高点 |

### 2.3 方块值

每个方块值使用 64 位保存，方块编号 0 表示空气。

| 63–34 | 33–16 | 15–12 | 11–0 |
| --- | --- | --- | --- |
| 保留 | 方块状态 | 光照 | 方块编号 |

方块编号范围为 0–4095，光照范围为 0–15，方块状态范围为 0–262143。引擎用 `VoxelValue.Packed` 的 `ulong` 表示打包值，游戏的方块读取、修改和画笔 API 用 `long` 传递同一打包值。`Terrain.ExtractContents`、`ExtractLight` 和 `ExtractData` 返回对应的 `int` 字段。 [VoxelValue](../Engine/Voxels/Chunks/VoxelValue.cs) · [Terrain 值辅助方法](../Game/Survivalcraft/Game/Terrain/Terrain.cs#L280)

### 2.4 TerrainVertex - 地形顶点

```cs
public struct TerrainVertex {
    public float X, Y, Z;           // 位置（12 字节）
    public short Tx, Ty;            // 纹理坐标（4 字节，归一化）
    public Color Color;             // 顶点颜色（4 字节，含光照）
    
    // 顶点声明
    public static readonly VertexDeclaration VertexDeclaration = new(
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementSemantic.Position),
        new VertexElement(12, VertexElementFormat.NormalizedShort2, VertexElementSemantic.TextureCoordinate),
        new VertexElement(16, VertexElementFormat.NormalizedByte4, VertexElementSemantic.Color)
    );
}
```

**顶点大小**：20 字节/顶点

### 2.5 TerrainGeometry - 几何数据

```cs
public class TerrainGeometry : IDisposable {
    // 七种子集，按渲染类型和朝向分类
    public TerrainGeometrySubset[] Subsets;  // 7 个子集
    
    // 便捷访问
    public TerrainGeometrySubset SubsetOpaque;        // 不透明（子集4）
    public TerrainGeometrySubset SubsetAlphaTest;     // Alpha测试（子集5）
    public TerrainGeometrySubset SubsetTransparent;   // 透明（子集6）
    
    // 按朝向分类的不透明子集（用于面剔除优化）
    public TerrainGeometrySubset[] OpaqueSubsetsByFace;  // 6 个朝向
    
    // 多纹理支持
    public Dictionary<Texture2D, TerrainGeometry> Draws;
    public Texture2D DefaultTexture;
}
```

**子集分类**：

| 索引 | 类型 | 用途 |
|------|------|------|
| 0-3 | 不透明（按朝向） | 面剔除优化 |
| 4 | 不透明（通用） | 无需面剔除的方块 |
| 5 | Alpha测试 | 叶子、栅栏等 |
| 6 | 透明 | 水、玻璃等 |

---

## 3. 地形更新与生成机制

### 3.1 TerrainUpdater 架构

`TerrainUpdater` 是地形更新的核心，采用多线程架构：

```mermaid
graph LR
    subgraph "主线程"
        U[Update]
        PFD[PrepareForDrawing]
        SRS[SendReceiveChunkStates]
    end
    
    subgraph "更新线程"
        TUF[ThreadUpdateFunction]
        SUF[SynchronousUpdateFunction]
        US[UpdateChunkSingleStep]
    end
    
    subgraph "同步机制"
        UE[AutoResetEvent<br/>更新事件]
        PE[ManualResetEvent<br/>暂停事件]
        UL[Lock<br/>参数锁]
    end
    
    U --> SRS
    U --> UE
    PFD --> UE
    
    TUF --> UE
    TUF --> PE
    TUF --> SUF
    SUF --> US
    US --> UE
```

### 3.2 更新位置管理

系统支持多个更新位置（如多人游戏时每个玩家一个）：

```cs
public struct UpdateLocation {
    public Vector3 Position;             // 三维更新位置
    public readonly Vector2 Center => Position.XZ;
    public Vector3? LastChunksUpdateCenter; // 上次更新中心
    public float VisibilityDistance;     // 可见距离
    public float ContentDistance;        // 内容生成距离
}

// 主线程设置更新位置
SetUpdateLocation(playerIndex, position, visibilityDistance, contentDistance);
```

### 3.3 Chunk 分配与释放

```mermaid
flowchart TD
    A[遍历已分配 Chunk] --> B{在更新范围内?}
    B -- 否 --> C[保存并释放]
    B -- 是 --> D[保留]
    
    E[遍历更新范围] --> F{Chunk 存在?}
    F -- 否 --> G[分配新 Chunk]
    F -- 是 --> H[检查坐标正确性]
    
    C --> J[调用 OnChunkDiscarding]
    J --> I[保存到存档]
    I --> K[FreeColumn]
    
    G --> L[AllocateColumn]
    L --> M[降级邻居状态]
```

### 3.4 状态更新流程

本地的独立分段生成器按请求掩码优先读取存档，并生成没有存档记录的分段。标准世界首次准备一个 XZ 列时运行四个整列生成阶段，再应用已验证的存档编辑。首次光照完成后，当前请求范围外的高度分段进入压缩暂存，随后按需恢复。联机客户端应用服务器提供的体素、光照和列元数据，收齐请求分段后进入网格阶段。 [本地流送](../Game/Survivalcraft/Game/Terrain/Streaming/TerrainUpdater.LocalStreaming.cs) · [联机分段应用](../Game/Survivalcraft/Game/Terrain/Streaming/TerrainUpdater.Network.cs#L135)

本地切换高度时先完成新分段的读取和生成，再保存并卸载离开窗口的分段。读取和生成失败时保留原驻留窗口，下一次更新可重新准备该批分段。 [换段提交](../Game/Survivalcraft/Game/Terrain/Streaming/TerrainUpdater.LocalStreaming.cs)

标准生成器可以从完整的地形列存档直接进入光照阶段。载入前会确认列元数据和全部高度分段都已写入，显式保存的全空气也算一个分段。只有部分编辑记录的地形列先生成天然地形，再应用编辑。模组注册的生成规则继续由生成阶段调用。 [地形列存档](../Game/Survivalcraft/Game/Terrain/Storage/TerrainStore.cs) · [生成状态](../Game/Survivalcraft/Game/Terrain/Streaming/TerrainUpdater.Generation.cs)

移除地表方块后，光照更新需要确认下一块最高方块的位置。标准世界可以直接查询压缩暂存中每个竖直格列的最高方块，跨越整个当前驻留窗口更新顶高。缺少中间分段的记录时保留上次确认的顶高。 [顶高更新](../Game/Survivalcraft/Game/Terrain/Lighting/TerrainUpdater.Lighting.cs) · [归档查询](../Engine/Voxels/Storage/VoxelSectionArchive.cs)

平坦世界在重新打开编辑过的地形列时，从压缩存档和生成规则重算顶高。移除最高方块时，只重算受影响的竖直格列，已驻留的方块优先，缺少存档记录的分段按生成规则计算。明确保存的空气覆盖原来的自然地形。高处新增方块时，顶高和方块在同一次写入生效。 [分段顶高合并](../Game/Survivalcraft/Game/Terrain/Streaming/TerrainUpdater.LocalStreaming.cs) · [存档查询](../Engine/Voxels/Storage/VoxelSectionStorage.cs)

实体移动用 `AreCollisionSectionsLoaded` 检查包围盒扫掠范围覆盖的区块。体素引擎按世界高度裁切范围，游戏按列查询分段驻留掩码。所需分段缺失时暂停移动，全列渲染状态可以仍在准备中。游戏子系统的射线查询用 `IsLocalSectionLoaded`，要求对应分段驻留且列已经推进到 `InvalidVertices1`，遇到尚未就绪的分段会结束查询。 [碰撞检查](../Game/Survivalcraft/Component/Movement/ComponentBody.cs#L825) · [碰撞分段掩码](../Game/Survivalcraft/Game/Terrain/Streaming/TerrainUpdater.Residency.cs#L18) · [射线查询](../Game/Survivalcraft/Subsystem/Terrain/SubsystemTerrain.cs#L106)

运动射线调用 `TryRaycastCollision`，沿路径按实际经过的区块检查驻留。它可以命中已加载的方块，即使路径更远处的区块仍在加载。先遇到缺失区块时返回 `false`，调用方在下一帧重试。弹射物和掉落物用它保持原位置与速度，直至所需地形就绪。 [运动射线](../Game/Survivalcraft/Subsystem/Terrain/SubsystemTerrain.cs)

### 3.5 地形内容生成

`ITerrainContentsGenerator` 提供统一的环境查询。`IColumnTerrainContentsGenerator` 定义四阶段生成，供洞穴、矿物和植被等需要读取地形上下文的规则使用。`ISectionTerrainContentsGenerator` 根据分段掩码生成内容，并单独生成列元数据。

**StandardTerrainGenerator 生成步骤**：

| Pass | 步骤 | 内容 |
|------|------|------|
| 1 | GenerateSurfaceParameters | 计算整列的温度和湿度 |
| 1 | GenerateLowerBaseSections | 生成下半部高度的基础体素 |
| 2 | GenerateUpperBaseSections | 生成上半部高度的基础体素 |
| 3 | GenerateCaves | 生成洞穴 |
| 3 | GeneratePockets | 生成泥土、沙砾等矿袋 |
| 3 | GenerateMinerals | 生成矿物（煤、铁、钻石等） |
| 3 | GenerateSurface | 生成地表方块 |
| 3 | PropagateFluidsDownwards | 流体向下传播 |
| 4 | GenerateGrassAndPlants | 生成草和植物 |
| 4 | GenerateTrees | 生成树木 |
| 4 | GenerateSnowAndIce | 生成雪和冰 |
| 4 | GenerateBedrockAndAir | 生成基岩和空气 |
| 4 | UpdateFluidIsTop | 标记流体顶面 |

洞穴在生成列内读取当前阶段的方块。到达边缘时按需采样邻列的天然水体，使同一种子的洞穴接缝稳定，邻列的加载时机和后续建造均独立于这次计算。 [洞穴边界](../Game/Survivalcraft/Game/Terrain/Generation/CaveWaterBoundary.cs) · [标准生成阶段注册](../Game/Survivalcraft/Game/Terrain/Generation/Standard/StandardTerrainGenerator.Pipeline.cs) · [基础体素生成](../Game/Survivalcraft/Game/Terrain/Generation/Standard/StandardTerrainGenerator.Density.cs)

### 3.6 光照系统

**阳光计算（GenerateChunkSunLightAndHeight）**：

```mermaid
flowchart TD
    A[从顶部向下扫描] --> B{遇到非空气?}
    B -- 否 --> C[设置天空光照]
    C --> A
    B -- 是 --> D[记录 TopHeight]
    
    D --> E[从底部向上扫描]
    E --> F{遇到透明方块?}
    F -- 否 --> G[设置光照为 0]
    G --> E
    F -- 是 --> H[记录 BottomHeight]
    
    H --> I[从 TopHeight 向下计算光照衰减]
    I --> J{方块透明?}
    J -- 是 --> K[衰减光照值]
    K --> I
    J -- 否 --> L[设置底部光照为 0]
```

**光源传播**：

```cs
// 收集光源
void GenerateChunkLightSources(TerrainColumn chunk) {
    // 1. 收集方块自身发光源
    // 2. 收集从邻居 Chunk 传播过来的光
}

// 传播光源
void PropagateLightSources() {
    foreach (var lightSource in m_lightSources) {
        // 向 6 个方向传播，遇到透明方块时衰减
        PropagateLightSource(x-1, y, z, light);
        PropagateLightSource(x+1, y, z, light);
        PropagateLightSource(x, y-1, z, light);
        PropagateLightSource(x, y+1, z, light);
        PropagateLightSource(x, y, z-1, light);
        PropagateLightSource(x, y, z+1, light);
    }
}
```

---

## 4. 地形编辑机制

### 4.1 TerrainBrush - 地形画笔

`TerrainBrush` 用于批量编辑地形，支持多种形状：

```cs
public class TerrainBrush {
    public struct Cell {
        public sbyte X, Y, Z;    // 相对坐标
        public long Value;       // 打包方块值
    }
    
    // 画笔定义
    public class Brush {
        public long m_value;                   // 固定值
        public Func<long?, long?> m_handler1;  // 基于当前值的处理器
        public Func<Point3, long?> m_handler2; // 基于位置的处理器
    }
    
    // 计数器
    public class Counter {
        public long m_value;                   // 目标值
        public Func<long?, int> m_handler1;    // 基于当前值的计数器
        public Func<Point3, int> m_handler2;   // 基于位置的计数器
    }
    
    private Dictionary<int, Cell> m_cellsDictionary;  // 单元格字典
    private Cell[] m_cells;                           // 编译后的数组
}
```

**关键方法**：

```cs
// 添加单元格
AddCell(x, y, z, brush);
AddBox(x, y, z, sizeX, sizeY, sizeZ, brush);
AddRay(x1, y1, z1, x2, y2, z2, sizeX, sizeY, sizeZ, brush);

// 绘制到地形
PaintFast(chunk, x, y, z);                    // 直接绘制
PaintFastSelective(chunk, x, y, z, onlyValue); // 选择性绘制
PaintFastAvoidWater(chunk, x, y, z);          // 避开水绘制
Paint(subsystemTerrain, x, y, z);             // 带通知绘制
```

### 4.2 SubsystemTerrain 变更接口

```cs
// 修改单个方块（带通知）
void ChangeCell(int x, int y, int z, long value,
    bool updateModificationCounter = true, MovingBlock movingBlock = null) {
    
    // 1. Mod 钩子
    // 2. 检查边界和分段驻留
    // 3. 去除光照后比较新旧方块值
    // 4. 设置新值
    // 5. 标记待保存分段，整列路径还增加修改计数器
    // 6. 降级邻居 Chunk 状态
    // 7. 记录修改位置
    // 8. 触发方块行为
}

// 破坏方块（带掉落和粒子）
void DestroyCell(int toolLevel, int x, int y, int z, long newValue,
    bool noDrop, bool noParticleSystem, MovingBlock movingBlock = null);
```

[地形画笔](../Game/Survivalcraft/Game/Terrain/Generation/TerrainBrush.cs) · [方块修改入口](../Game/Survivalcraft/Subsystem/Terrain/SubsystemTerrain.cs#L173)

**修改通知流程**：

```mermaid
sequenceDiagram
    participant ST as SubsystemTerrain
    participant T as Terrain
    participant TU as TerrainUpdater
    participant SBB as SubsystemBlockBehaviors
    
    ST->>T: SetCellValueFast
    ST->>TU: DowngradeChunkNeighborhoodState
    Note over TU: 降级到 InvalidLight
    
    ST->>ST: 记录到 m_modifiedCells
    
    loop 每帧 Update
        ST->>ST: ProcessModifiedCells
        ST->>SBB: OnNeighborBlockChanged
    end
```

---

## 5. 地形渲染机制

`TerrainUpdater.GenerateChunkVertices` 按 `VisibleSectionMask` 选取可见高度，分奇偶两轮处理。生成前比较分段内容哈希，未变化的分段复用原几何。方块通过 `Block.GenerateTerrainVertices` 生成各自的顶点，普通立方体使用引擎的 `VoxelCubeMesher` 枚举面并构建索引。`TerrainRenderer` 按纹理合并新几何并上传 GPU。 [分段网格](../Game/Survivalcraft/Game/Terrain/Rendering/TerrainUpdater.Meshing.cs) · [立方体网格](../Engine/Voxels/Meshing/VoxelCubeMesher.cs) · [GPU 缓冲上传](../Game/Survivalcraft/Game/Terrain/Rendering/TerrainRenderer.cs#L271)

以下是 `TerrainRenderer` 的具体流程

### 5.1 渲染流程

```mermaid
sequenceDiagram
    participant C as Camera
    participant ST as SubsystemTerrain
    participant TR as TerrainRenderer
    participant TU as TerrainUpdater
    participant GPU as GPU
    
    Note over C: 绘制开始
    
    ST->>TU: PrepareForDrawing
    TU->>TU: SetUpdateLocation
    
    ST->>TR: PrepareForDrawing
    loop 每个 Chunk
        alt 有新几何数据
            TR->>GPU: SetupTerrainColumnGeometryVertexIndexBuffers
        end
        alt 在视野内
            TR->>TR: 添加到 m_chunksToDraw
        end
    end
    
    ST->>TR: DrawOpaque
    loop 每个 Chunk
        TR->>GPU: DrawIndexed (不透明)
    end
    
    ST->>TR: DrawAlphaTested
    loop 每个 Chunk
        TR->>GPU: DrawIndexed (Alpha测试)
    end
    
    Note over C: 透明物体 Pass
    
    ST->>TR: DrawTransparent
    loop 每个 Chunk
        TR->>GPU: DrawIndexed (透明)
    end
```

### 5.2 几何数据编译

```cs
static void CompileDrawSubsets(TerrainGeometry[] chunkSliceGeometries,
    DynamicArray<TerrainColumnGeometry.Buffer> buffers) {
    
    // 1. 统计每个纹理的顶点/索引数量
    // 2. 按纹理分组创建 Buffer
    // 3. 设置每个子集在 Buffer 中的范围
    // 4. 将顶点和索引数据写入 GPU Buffer
}
```

**Buffer 结构**：

```cs
public class Buffer : IDisposable {
    public VertexBuffer VertexBuffer;        // 顶点缓冲
    public IndexBuffer IndexBuffer;          // 索引缓冲
    public Texture2D Texture;                // 关联纹理
    
    // 七个子集的范围
    public int[] SubsetIndexBufferStarts = new int[7];
    public int[] SubsetIndexBufferEnds = new int[7];
    public int[] SubsetVertexBufferStarts = new int[7];
    public int[] SubsetVertexBufferEnds = new int[7];
}
```

### 5.3 渲染状态

| Pass | 混合模式 | 深度测试 | 剔除模式 | Shader |
|------|----------|----------|----------|--------|
| DrawOpaque | Opaque | 读写 | 逆时针剔除 | Opaque.vsh/psh |
| DrawAlphaTested | Opaque | 读写 | 逆时针剔除 | AlphaTested.vsh/psh |
| DrawTransparent | AlphaBlend | 读写 | 水下顺时针 | Transparent.vsh/psh |

### 5.4 面剔除优化

```cs
// 根据相机位置确定需要渲染的子集
int subsetsMask = 16;  // 默认渲染中心子集

if (viewPosition.Z > chunk.BoundingBox.Min.Z) subsetsMask |= 1;  // +Z 面
if (viewPosition.X > chunk.BoundingBox.Min.X) subsetsMask |= 2;  // +X 面
if (viewPosition.Z < chunk.BoundingBox.Max.Z) subsetsMask |= 4;  // -Z 面
if (viewPosition.X < chunk.BoundingBox.Max.X) subsetsMask |= 8;  // -X 面

DrawTerrainColumnGeometrySubsets(shader, chunk, subsetsMask);
```

### 5.5 Chunk 淡入效果

```cs
// 开始淡入
void StartChunkFadeIn(Camera camera, TerrainColumn chunk) {
    // 计算 Chunk 四角到相机的最小距离
    float hazeEnd = Math.Min(distances);
    chunk.HazeEnds[gameWidgetIndex] = hazeEnd;
}

// 逐帧淡入
void RunChunkFadeIn(Camera camera, TerrainColumn chunk) {
    chunk.HazeEnds[gameWidgetIndex] += 32f * Time.FrameDuration;
    if (hazeEnd >= VisibilityRange) {
        // 淡入完成
    }
}
```

---

## 6. 地形序列化与存储

`TerrainStore` 通过 `VoxelSectionStorage` 读写 `Regions3D/`。区块数据用 XYZ 坐标寻址，同一高度的 16×16 个横向区块共享区域文件。列元数据单独按 XZ 保存，每列包含 256 个小端 `int`。

`VoxelChunkCodec` 为全空气、同质区块和普通区块选择对应编码。普通区块按内存顺序使用游程编码。磁盘区块记录省略逐格光照，列元数据保留天光边界。联机快照和内存压缩暂存保留逐格光照。缺少记录允许生成或保留该分段，显式保存的空气则覆盖生成结果。读取或解码失败会报告错误并中止此次加载。整列恢复先验证所有编辑记录，再应用列元数据和分段。 [分段编解码](../Engine/Voxels/Storage/VoxelChunkCodec.cs) · [区块存储](../Engine/Voxels/Storage/VoxelSectionStorage.cs) · [编辑恢复](../Game/Survivalcraft/Game/Terrain/Storage/TerrainStore.cs#L47)

本地按高度加载的世界只保存驻留范围中发生修改的区块。驱逐前先保存，写入成功后清除脏标记。游戏可查询列中是否有未保存的修改或已保存的编辑记录。所有高度共享有界区域文件缓存。导入、导出和快照保留 `Regions3D/` 相对目录。 [区域文件缓存](../Engine/Voxels/Storage/RegionFileStorage.cs) · [保存和驱逐顺序](../Game/Survivalcraft/Game/Terrain/Streaming/TerrainUpdater.LocalStreaming.cs#L66)

## 7. 核心流程图

### 7.1 完整更新流程

```mermaid
flowchart TB
    subgraph "主线程"
        direction TB
        A[SubsystemTerrain.Update] --> B[TerrainUpdater.Update]
        B --> C{天空亮度变化?}
        C -- 是 --> D[降级所有 Chunk 到 InvalidLight]
        C -- 否 --> E{季节变化?}
        E -- 是 --> F[降级所有 Chunk 到 InvalidVertices1]
        E -- 否 --> G[处理更新位置]
        G --> H[分配/释放 Chunk]
        H --> I[发送/接收 Chunk 状态]
        I --> J[通知方块行为]
    end
    
    subgraph "更新线程"
        direction TB
        K[ThreadUpdateFunction] --> L[SynchronousUpdateFunction]
        L --> M[FindBestChunkToUpdate]
        M --> N[UpdateChunkSingleStep]
        N --> O{达到目标状态?}
        O -- 否 --> N
        O -- 是 --> P{还有 Chunk?}
        P -- 是 --> M
        P -- 否 --> Q[等待下一帧]
    end
```

### 7.2 Chunk 生命周期

```mermaid
flowchart TD
    A[玩家接近] --> B[AllocateColumn]
    B --> C[State = NotLoaded]
    
    C --> D{分段来源}
    D -- 本地独立分段 --> D1[读存档并生成缺少的分段]
    D -- 本地压缩暂存 --> D3[恢复所需分段]
    D1 --> E[State = InvalidLight]
    D3 --> E
    D -- 整列首次准备 --> F[开始整列生成]
    D -- 联机客户端 --> D2[收齐请求范围内的服务器分段]
    
    F --> G[Pass1 气候与下半部基础体素]
    G --> H[Pass2 上半部基础体素]
    H --> I[Pass3: 洞穴矿物]
    I --> J[Pass4: 植被装饰]
    J --> J1[验证并应用存档编辑]
    J1 --> E
    
    E --> K[计算阳光和高度]
    K --> L[传播光源]
    L --> M0{首次完成整列光照?}
    M0 -- 是 --> M1[停放范围外分段]
    M0 -- 否 --> M[生成顶点 Pass1]
    M1 --> M
    D2 --> M
    M --> N[生成顶点 Pass2]
    N --> O[State = Valid]
    
    O --> P{玩家远离?}
    P -- 否 --> Q{方块变更?}
    Q -- 是 --> R[降级状态]
    R --> K
    Q -- 否 --> O
    
    P -- 是 --> T[OnChunkDiscarding]
    T --> S[SaveChunk]
    S --> U[FreeColumn]
```

### 7.3 方块变更流程

```mermaid
sequenceDiagram
    participant Game as 游戏逻辑
    participant ST as SubsystemTerrain
    participant T as Terrain
    participant TC as TerrainColumn
    participant TU as TerrainUpdater
    participant SBB as SubsystemBlockBehaviors
    
    Game->>ST: ChangeCell(x, y, z, value)
    ST->>ST: Mod 钩子检查
    ST->>T: GetCellValueFast
    T-->>ST: oldValue
    ST->>T: SetCellValueFast
    ST->>TC: 标记已修改分段
    ST->>TU: DowngradeChunkNeighborhoodState
    Note over TU: 降级到 InvalidLight<br/>范围 = 1
    
    ST->>ST: 记录到 m_modifiedCells
    
    Note over ST: 下一帧 Update
    ST->>ST: ProcessModifiedCells
    loop 每个修改的单元格
        ST->>SBB: OnNeighborBlockChanged
    end
```

---

## 附录：关键类关系图

```mermaid
classDiagram
    class SubsystemTerrain {
        +Terrain Terrain
        +TerrainUpdater TerrainUpdater
        +TerrainRenderer TerrainRenderer
        +TerrainStore TerrainSerializer
        +ITerrainContentsGenerator TerrainContentsGenerator
        +ChangeCell()
        +DestroyCell()
        +Raycast()
    }
    
    class Terrain {
        -VoxelColumnIndex~TerrainColumn~ m_chunksByCoordinates
        +HashSet~TerrainColumn~ m_allocatedChunks
        +AllocateColumn()
        +FreeColumn()
        +GetCellValue()
        +SetCellValueFast()
    }
    
    class TerrainColumn {
        +Point2 Coords
        +Point2 Origin
        -VoxelChunkColumn m_sections
        +int[] Shafts
        +TerrainColumnState State
        +TerrainGeometry[] ChunkSliceGeometries
    }
    
    class TerrainUpdater {
        +UpdateLocations
        +UpdateChunkSingleStep()
        +DowngradeChunkNeighborhoodState()
    }
    
    class TerrainRenderer {
        +DrawOpaque()
        +DrawAlphaTested()
        +DrawTransparent()
    }
    
    class ITerrainContentsGenerator {
        <<interface>>
        +CalculateTemperature()
        +CalculateHumidity()
        +CalculateMountainRangeFactor()
    }

    class IColumnTerrainContentsGenerator {
        <<interface>>
        +GenerateChunkContentsPass1()
        +GenerateChunkContentsPass2()
        +GenerateChunkContentsPass3()
        +GenerateChunkContentsPass4()
    }

    class ISectionTerrainContentsGenerator {
        <<interface>>
        +GenerateColumnMetadata()
        +GenerateSections()
    }
    
    class TerrainBrush {
        +ReadOnlySpan~Cell~ Cells
        +Paint()
        +AddBox()
        +AddRay()
    }
    
    class PlantsManager {
        <<static>>
        +m_treeBrushesByType
        +m_treeTrunksByType
        +m_treeLeavesByType
        +GenerateRandomTreeType()
        +GenerateRandomPlantValue()
        +CalculateTreeProbability()
        +GetTreeBrushes()
    }
    
    class WorldSettings {
        +BiomeSize
        +TemperatureOffset
        +HumidityOffset
        +TerrainGenerationMode
        +IslandSize
    }
    
    SubsystemTerrain --> Terrain
    SubsystemTerrain --> TerrainUpdater
    SubsystemTerrain --> TerrainRenderer
    SubsystemTerrain --> ITerrainContentsGenerator
    ITerrainContentsGenerator <|-- IColumnTerrainContentsGenerator
    ITerrainContentsGenerator <|-- ISectionTerrainContentsGenerator
    Terrain --> TerrainColumn
    TerrainUpdater --> TerrainColumn
    TerrainRenderer --> TerrainColumn
    ITerrainContentsGenerator --> TerrainBrush
    ITerrainContentsGenerator --> TerrainColumn
    ITerrainContentsGenerator --> PlantsManager
    ITerrainContentsGenerator --> WorldSettings
    PlantsManager --> TerrainBrush
```

---

## 8. 生物群系生成机制

Survivalcraft 没有显式的 "Biome" 类，而是通过**温度、湿度、山地因子**等参数的组合来隐式定义不同类型的地形区域。这种设计使得生物群系之间的过渡更加自然平滑。

### 8.1 核心环境参数

```mermaid
flowchart LR
    subgraph "噪声输入"
        S[世界种子 Seed]
        TO[m_temperatureOffset]
        HO[m_humidityOffset]
        MO[m_mountainsOffset]
    end
    
    subgraph "Simplex Noise 生成"
        TN[温度噪声<br/>频率: 0.0015/BiomeSize]
        HN[湿度噪声<br/>频率: 0.0012/BiomeSize]
        MN[山地噪声<br/>频率: 0.0006/BiomeSize]
    end
    
    subgraph "输出参数"
        T[温度 Temperature<br/>范围: 0-15]
        H[湿度 Humidity<br/>范围: 0-15]
        M[山地因子 MountainFactor<br/>范围: 0-1]
    end
    
    S --> TN
    S --> HN
    S --> MN
    TO --> TN
    HO --> HN
    MO --> MN
    
    TN --> T
    HN --> H
    MN --> M
```

#### 参数计算公式

```cs
// 温度计算 (值范围 0-15)
int CalculateTemperature(float x, float z) {
    return Math.Clamp(
        (int)(MathUtils.Saturate(
            3f * SimplexNoise.OctavedNoise(
                x + m_temperatureOffset.X, 
                z + m_temperatureOffset.Y, 
                0.0015f / TGBiomeScaling,  // 频率
                5,                          // octave 数
                2f,                         // 振幅倍增
                0.6f                        // 持久度
            ) - 1.1f + m_worldSettings.TemperatureOffset / 16f
        ) * 16f),
        0, 15
    );
}

// 湿度计算 (值范围 0-15)
int CalculateHumidity(float x, float z) {
    return Math.Clamp(
        (int)(MathUtils.Saturate(
            3f * SimplexNoise.OctavedNoise(
                x + m_humidityOffset.X, 
                z + m_humidityOffset.Y, 
                0.0012f / TGBiomeScaling,
                5, 2f, 0.6f
            ) - 0.9f + m_worldSettings.HumidityOffset / 16f
        ) * 16f),
        0, 15
    );
}

// 山地因子计算 (值范围 0-1)
float CalculateMountainRangeFactor(float x, float z) {
    return SimplexNoise.OctavedNoise(
        x + m_mountainsOffset.X,
        z + m_mountainsOffset.Y,
        TGMountainRangeFreq / TGBiomeScaling,  // 默认 0.0006/BiomeSize
        3, 1.91f, 0.75f, true
    );
}
```

#### 可调参数（WorldSettings）

| 参数 | 说明 | 默认值 |
|------|------|--------|
| `BiomeSize` | 生物群系大小倍率 | 1.0 |
| `TemperatureOffset` | 全局温度偏移 | 0 |
| `HumidityOffset` | 全局湿度偏移 | 0 |

### 8.2 生物群系类型与条件

游戏通过参数组合隐式定义以下生物群系类型：

```mermaid
flowchart TD
    A[位置坐标 x, z] --> B{温度 > 8?<br/>湿度 < 8?<br/>山地因子 < 0.97?}
    
    B -- 是 --> C[沙漠/沙滩<br/>沙子基底]
    B -- 否 --> D{温度 <= 8?}
    
    D -- 是 --> E[寒冷地区<br/>雪、冰]
    D -- 否 --> F{湿度范围?}
    
    F -- 湿度 >= 6 --> G[森林/草原<br/>草地基底]
    F -- 湿度 < 6 --> H[干旱平原<br/>草地/沙地]
    
    C --> I{海岸距离 < 16?}
    I -- 是 --> J[沙滩]
    I -- 否 --> K[沙漠]
    
    E --> L{高度 > 120?}
    L -- 是 --> M[高山雪原]
    L -- 否 --> N[冰原/冻土]
```

#### 生物群系判定逻辑

| 生物群系 | 温度 | 湿度 | 山地因子 | 其他条件 |
|----------|------|------|----------|----------|
| **沙漠** | > 8 | < 8 | < 0.97 | 距海 > 16 格 |
| **沙滩** | > 8 | < 8 | < 0.97 | 距海 ≤ 16 格 |
| **冰原** | ≤ 8 | 任意 | 任意 | 高度 ≤ 120 |
| **高山雪原** | ≤ 8 | 任意 | 任意 | 高度 > 120 |
| **森林** | 4-15 | ≥ 6 | < 0.9 | - |
| **草原** | 4-15 | ≥ 6 | ≥ 0.9 | - |
| **干旱平原** | > 4 | < 6 | < 0.9 | - |

### 8.3 地表方块生成

在 `GenerateSurface` 方法中，根据环境参数决定地表方块类型：

```cs
void GenerateSurface(TerrainColumn chunk) {
    // 遍历每个水平位置
    for (int i = 0; i < 16; i++) {
        for (int j = 0; j < 16; j++) {
            int temperature = terrain.GetTemperature(x, z);
            int humidity = terrain.GetHumidity(x, z);
            
            // 根据温度和高度决定地表方块
            if (height > 120 && IsPlaceFrozen(temperature, height)) {
                surfaceBlock = BlockIds.Ice;
            }
            else if (temperature > 4 && temperature < 7) {
                surfaceBlock = BlockIds.Gravel;
            }
            else {
                surfaceBlock = BlockIds.Sand;
            }
            // ... 更多条件
        }
    }
}
```

生成器用世界方块注册表解析 `BlockIds`。地表处理先寻找最上面的不透明方块，再根据原材质、气候、高度和水面选择覆盖物。 [地表条件](../Game/Survivalcraft/Game/Terrain/Generation/Standard/StandardTerrainGenerator.Surface.cs#L15) · [世界方块编号分配](../Game/Survivalcraft/Game/Blocks/BlockIndexAllocator.cs)

### 8.4 植被生成

植被生成在 Pass 4 中进行，根据温度和湿度选择合适的植被类型。

#### 树木类型选择

```mermaid
graph LR
    subgraph "温度-湿度矩阵"
        T0["温度 0"] --> S["云杉 Spruce<br/>高云杉 TallSpruce"]
        T4["温度 4"] --> O["橡树 Oak"]
        T8["温度 8"] --> B["白桦 Birch"]
        T12["温度 12"] --> P["白杨 Poplar"]
    end
    
    subgraph "特殊条件"
        LowH["湿度 < 6"] --> M["含羞草 Mimosa<br/>（沙漠边缘）"]
        HighY["高度 > 85"] --> TP["白杨 Poplar"]
    end
```

#### 树木生成概率函数

`PlantsManager.CalculateTreeProbability` 定义了每种树木的生成概率：

| 树类型 | 温度范围 | 湿度范围 | 高度范围 | 特点 |
|--------|----------|----------|----------|------|
| **Oak 橡树** | 4-10 最佳 | 6+ | < 82 | 温暖湿润地区 |
| **Birch 白桦** | 5-11 | 任意 | < 82 | 温带地区 |
| **Spruce 云杉** | 0-6（寒冷） | 3-12 | 任意 | 寒冷地区 |
| **TallSpruce 高云杉** | 0-6 | 9-15 | < 95 | 高海拔湿润寒冷 |
| **Mimosa 含羞草** | 2-12 | 0-4 | 任意 | 干旱温暖地区 |
| **Poplar 白杨** | 4-12 | 3+ | 85-92 | 中高海拔 |

```cs
// 概率计算示例：橡树
float CalculateTreeProbability(TreeType.Oak, int temperature, int humidity, int y) {
    return RangeProbability(temperature, 4f, 10f, 15f, 15f)  // 温度 4-10 最佳
         * RangeProbability(humidity, 6f, 8f, 15f, 15f)      // 湿度 6+ 最佳
         * RangeProbability(y, 0f, 0f, 82f, 87f);            // 高度 < 82
}

// RangeProbability: 梯形概率函数
// v < a: 0
// a <= v < b: 线性增长 0→1
// b <= v <= c: 1 (最佳区)
// c < v <= d: 线性下降 1→0
// v > d: 0
```

#### 其他植被生成

| 植被类型 | 条件 | 说明 |
|----------|------|------|
| **高草** | 湿度 ≥ 6 | 草地地表 |
| **花** | 湿度 ≥ 6，随机 | 低概率 |
| **仙人掌** | 温度 > 8，湿度 < 6 | 沙漠地区 |
| **南瓜** | 温度 > 6，湿度 ≥ 10 | 湿润地区 |
| **海草/海带** | 海岸附近 | 水下植被 |
| **常春藤** | 温度 ≥ 10，湿度 ≥ 10 | 热带湿润地区 |

### 8.5 雪和冰生成

在 `GenerateSnowAndIce` 方法中处理：

```cs
void GenerateSnowAndIce(TerrainColumn chunk) {
    for (int i = 0; i < 16; i++) {
        for (int j = 0; j < 16; j++) {
            int temperature = chunk.GetTemperatureFast(i, j);
            
            // 检查是否冻结（温度 <= 8 且高度足够）
            if (!SubsystemWeather.IsPlaceFrozen(temperature, height)) {
                continue;
            }
            
            if (block is WaterBlock) {
                // 水面结冰
                chunk.SetCellValueFast(i, height, j, BlockIds.Ice);
                // 可能覆盖雪
                if (ShaftHasSnowOnIce(x, z)) {
                    chunk.SetCellValueFast(i, height + 1, j, BlockIds.Snow);
                }
            }
            else if (CanSupportSnow(block)) {
                // 陆地覆盖雪
                chunk.SetCellValueFast(i, height + 1, j, BlockIds.Snow);
            }
        }
    }
}
```

### 8.6 生物群系过渡与平滑

由于使用连续的噪声函数，生物群系之间会自然过渡：

```mermaid
graph LR
    A[沙漠] -->|温度下降| B[草原]
    B -->|温度继续下降| C[森林]
    C -->|温度很低| D[冰原]
    
    A -->|湿度上升| E[稀树草原]
    D -->|湿度下降| F[冻土]
```

**关键过渡参数**：
- `TGBiomeScaling`：控制噪声频率，值越大生物群系越大
- `m_temperatureOffset` / `m_humidityOffset`：随机偏移，确保每个世界的生物群系分布不同

### 8.7 地形高度与生物群系的关系

```cs
float CalculateHeight(float x, float z) {
    float mountainFactor = CalculateMountainRangeFactor(x, z);
    
    // 山地因子影响地形高度
    float hillsStrength = TGHillsStrength * Squish(mountainFactor, 0.72f, 0.89f);
    float mountainsStrength = TGMountainsStrength * Squish(mountainFactor, 0.89f, 1.0f);
    
    // 湿度影响（湿度高时降低山地）
    float humidityFactor = mountainFactor - 0.01f * humidity;
    
    // 最终高度
    return baseHeight + hillsStrength * hillsNoise + mountainsStrength * mountainsNoise;
}
```

### 8.8 模组扩展点

模组可以通过以下方式自定义生物群系：

需要替换整个地形生成器时，可以注册并实现 `CreateTerrainContentsGenerator`。世界初始化时采用第一个返回有效生成器的模组。可独立生成任意高度分段的实现使用 `ISectionTerrainContentsGenerator`。需要完整地形列作为上下文的实现使用 `IColumnTerrainContentsGenerator`，流送阶段会在地形生成完成后按玩家高度管理分段。

1. **StandardTerrainGeneratorInitialize 钩子**：修改生成参数
   ```cs
   public override void StandardTerrainGeneratorInitialize(
       StandardTerrainGenerator generator, SubsystemTerrain subsystemTerrain) {
       // 修改参数
       generator.TGBiomeScaling = 2.0f;  // 更大的生物群系
       generator.TGHillsStrength = 50f;  // 更高的丘陵
   }
   ```

2. **添加新的 ChunkGenerationStep**：
   ```cs
   generator.ChunkGenerationStep4.Add(
       new ChunkGenerationStep(1500, chunk => GenerateCustomBiome(chunk))
   );
   ```

3. **PlantsManager 扩展**：添加新的树木类型

---

## 总结

Survivalcraft 的地形系统是一个精心设计的高性能体素引擎，具有以下特点：

1. **分层架构**：数据层、管理层、生成层职责清晰
2. **状态机驱动**：Chunk 通过状态转换实现渐进式加载
3. **多线程更新**：主线程和更新线程通过事件同步
4. **高效存储**：区块游程编码，按 XYZ 存储
5. **灵活渲染**：分 Pass 渲染，支持多种材质和透明度
6. **隐式生物群系**：通过温度/湿度/山地因子组合实现自然的生物群系过渡

理解这些核心机制，有助于进行模组开发、性能优化或功能扩展。
