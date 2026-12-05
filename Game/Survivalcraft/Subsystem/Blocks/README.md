# 世界方块服务

管理方块行为分派、方块实体、区块扫描、贴图和移动中的方块。

## 文件说明

- [`SubsystemBlockBehaviors.cs`](SubsystemBlockBehaviors.cs) · 根据方块定义取得行为列表并分派方块事件。
- [`SubsystemBlockEntities.cs`](SubsystemBlockEntities.cs) · 维护地形位置和方块实体的对应关系。
- [`SubsystemBlocksManager.cs`](SubsystemBlocksManager.cs) · 加载、恢复当前世界的方块表并保存资源 ID 和世界编号映射。
- [`SubsystemBlocksScanner.cs`](SubsystemBlocksScanner.cs) · 负责世界内的地形方块扫描，子系统模板为 `BlocksScanner`。
- [`SubsystemBlocksTexture.cs`](SubsystemBlocksTexture.cs) · 负责世界内的方块纹理，子系统模板为 `BlocksTexture`。主要入口包括 `LoadBlocksTexture`、`DisposeBlocksTexture`、`Display_DeviceReset`。
- [`SubsystemEditableItemBehavior.cs`](SubsystemEditableItemBehavior.cs) · 负责世界内的可编辑物品。主要入口包括 `GetBlockData`、`SetBlockData`、`GetItemData`。
- [`SubsystemMovingBlocks.cs`](SubsystemMovingBlocks.cs) · 负责世界内的移动方块，子系统模板为 `MovingBlocks`。主要入口包括 `UpdateBox`、`BoundingBox`、`AddMovingBlockSet`。

## 相关入口

- [行为分派](SubsystemBlockBehaviors.cs)
