using Engine;
using Engine.Voxels;

namespace Game {
    public partial class SubsystemTerrain {
        readonly Lock m_modifiedCellsLock = new();
        readonly HashSet<Point3> m_modifiedCells = [];
        List<BlockDropValue> m_dropValues = [];
        List<Point3> m_pendingNeighborNotifications = [];
        List<Point3> m_activeNeighborNotifications = [];
        bool m_dispatchingNeighborChanges;

        static readonly Point3[] s_neighborOffsets = [
            new(0, 0, 0),
            new(-1, 0, 0),
            new(1, 0, 0),
            new(0, -1, 0),
            new(0, 1, 0),
            new(0, 0, -1),
            new(0, 0, 1)
        ];

        void RecordModifiedCell(Point3 position) {
            lock (m_modifiedCellsLock) {
                if (m_modifiedCells.Add(position)) {
                    m_pendingNeighborNotifications.Add(position);
                }
            }
        }

        public virtual void ProcessModifiedCells() {
            lock (m_modifiedCellsLock) {
                if (m_dispatchingNeighborChanges || m_pendingNeighborNotifications.Count == 0) {
                    return;
                }

                m_dispatchingNeighborChanges = true;
                (m_pendingNeighborNotifications, m_activeNeighborNotifications) = (m_activeNeighborNotifications, m_pendingNeighborNotifications);
                m_modifiedCells.Clear();
            }

            try {
                // 回调引起的修改进入下一批，允许回调再次请求处理而不打断当前批次。
                foreach (Point3 source in m_activeNeighborNotifications) {
                    foreach (Point3 offset in s_neighborOffsets) {
                        NotifyModifiedCellNeighbor(source, offset);
                    }
                }
            }
            finally {
                lock (m_modifiedCellsLock) {
                    m_activeNeighborNotifications.Clear();
                    m_dispatchingNeighborChanges = false;
                }
            }
        }

        void NotifyModifiedCellNeighbor(Point3 source, Point3 offset) {
            long x = (long)source.X + offset.X;
            int y = source.Y + offset.Y;
            long z = (long)source.Z + offset.Z;
            if (x is < int.MinValue or > int.MaxValue || z is < int.MinValue or > int.MaxValue
                || !Terrain.IsCellValid((int)x, y, (int)z)) {
                return;
            }

            int contents = Terrain.GetCellContents((int)x, y, (int)z);
            foreach (SubsystemBlockBehavior behavior in m_subsystemBlockBehaviors.GetBlockBehaviors(contents)) {
                try {
                    behavior.OnNeighborBlockChanged((int)x, y, (int)z, source.X, source.Y, source.Z);
                }
                catch (Exception error) {
                    Log.Error($"Neighbor notification failed for {behavior.GetType().Name} at ({x}, {y}, {z}): {error}");
                }
            }
        }

        public virtual void ChangeCell(int x, int y, int z, long value, bool updateModificationCounter = true, MovingBlock movingBlock = null) {
            ChangeCell(x, y, z, value, updateModificationCounter, movingBlock, false);
        }

        public virtual void ChangeCell(int x, int y, int z, long value, bool updateModificationCounter, MovingBlock movingBlock, bool fromNetwork) {
            TryChangeCell(new Point3(x, y, z), value, updateModificationCounter, movingBlock, fromNetwork);
        }

        public virtual bool TryChangeCell(Point3 position, long value, bool updateModificationCounter = true, MovingBlock movingBlock = null,
            bool fromNetwork = false, long? expectedValue = null) {
            int x = position.X;
            int y = position.Y;
            int z = position.Z;
            bool skip = false;
            ModsManager.HookAction(
                "TerrainChangeCell",
                loader => {
                    loader.TerrainChangeCell(this, x, y, z, value, out bool veto);
                    skip |= veto;
                    return false;
                }
            );
            if (skip || !Terrain.IsCellValid(x, y, z)) {
                return false;
            }
            TerrainColumn chunkAtCell = Terrain.GetColumnAtCell(x, z);
            if (chunkAtCell == null) {
                return false;
            }
            long cellValueFast;
            lock (chunkAtCell.SectionMutationLock) {
                uint section = 1u << (y >> VoxelChunk.SizeBits);
                bool isClient = NetworkManager.IsClientRunning;
                if ((chunkAtCell.UsesLocalSectionStreaming && (chunkAtCell.ResidentSectionMask & section) == 0)
                    || (isClient && (chunkAtCell.NetworkSectionMask & section) == 0)) {
                    return false;
                }
                int localX = x & TerrainColumn.SizeMinusOne;
                int localZ = z & TerrainColumn.SizeMinusOne;
                cellValueFast = Terrain.ReplaceLight(chunkAtCell.GetCellValueFast(localX, y, localZ), 0);
                value = Terrain.ReplaceLight(value, 0);
                if (value == cellValueFast || expectedValue is long expected && Terrain.ReplaceLight(expected, 0) != cellValueFast) {
                    return false;
                }
                chunkAtCell.SetCellValueFast(localX, y, localZ, value);
                // 新顶高随方块一起提交，分段可能在光照更新前就被保存并移出。
                if (!isClient && Terrain.ExtractContents(value) != BuiltInBlocks.Air && y > chunkAtCell.GetTopHeightFast(localX, localZ)) {
                    chunkAtCell.SetTopHeightFast(localX, localZ, y);
                    if (chunkAtCell.TracksNetworkShaftChanges && NetworkManager.IsServerRunning) {
                        TerrainUpdater.RecordNetworkShaftChange(chunkAtCell, localX, localZ);
                    }
                }
                else if (!isClient && y > 0 && Terrain.ExtractContents(value) == BuiltInBlocks.Air
                    && y == chunkAtCell.GetTopHeightFast(localX, localZ) && TerrainContentsGenerator is FlatTerrainGenerator) {
                    // 在分段移出或下次光照前合并同一格列的顶高修改。
                    (chunkAtCell.PendingFlatTopShafts ??= []).Add((byte)(localX + localZ * TerrainColumn.Size));
                }
                if (updateModificationCounter) {
                    chunkAtCell.DirtySectionMask |= section;
                    if (!chunkAtCell.UsesLocalSectionStreaming) {
                        chunkAtCell.ModificationCounter++;
                    }
                }
            }
            TerrainUpdater.DowngradeChunkNeighborhoodState(chunkAtCell.Coords, 1, TerrainColumnState.InvalidLight, false);
            RecordModifiedCell(position);
            try {
                ChangeCellToBehavior(x, y, z, cellValueFast, value, movingBlock);
            }
            catch (Exception e) {
                Log.Error($"Block behavior on terrain change execute error: {e}");
            }
            if (!fromNetwork) {
                ModsManager.HookAction("OnNetworkTerrainCellChanged", loader => loader.OnNetworkTerrainCellChanged(this, x, y, z, value));
            }
            return true;
        }

        public virtual void ChangeCellToBehavior(int x, int y, int z, long oldValue, long newValue, MovingBlock movingBlock) {
            int num = Terrain.ExtractContents(oldValue);
            int num2 = Terrain.ExtractContents(newValue);
            SubsystemBlockBehavior[] blockBehaviors = m_subsystemBlockBehaviors.GetBlockBehaviors(Terrain.ExtractContents(oldValue));
            SubsystemBlockBehavior[] blockBehaviors2 = m_subsystemBlockBehaviors.GetBlockBehaviors(Terrain.ExtractContents(newValue));
            if (movingBlock?.MovingBlockSet != null) {
                if (movingBlock.MovingBlockSet.Stopped) {
                    for (int j = 0; j < blockBehaviors2.Length; j++) {
                        blockBehaviors2[j].OnBlockStopMoving(newValue, oldValue, x, y, z, movingBlock);
                    }
                }
                else {
                    for (int j = 0; j < blockBehaviors.Length; j++) {
                        blockBehaviors[j].OnBlockStartMoving(oldValue, newValue, x, y, z, movingBlock);
                    }
                }
                return;
            }
            if (num2 != num) {
                for (int i = 0; i < blockBehaviors.Length; i++) {
                    blockBehaviors[i].OnBlockRemoved(oldValue, newValue, x, y, z);
                }
                for (int j = 0; j < blockBehaviors2.Length; j++) {
                    blockBehaviors2[j].OnBlockAdded(newValue, oldValue, x, y, z);
                }
            }
            else {
                for (int k = 0; k < blockBehaviors2.Length; k++) {
                    blockBehaviors2[k].OnBlockModified(newValue, oldValue, x, y, z);
                }
            }
        }

        public virtual void DestroyCell(int toolLevel, int x, int y, int z, long newValue, bool noDrop, bool noParticleSystem,
            MovingBlock movingBlock = null) {
            TryDestroyCell(toolLevel, new Point3(x, y, z), newValue, noDrop, noParticleSystem, movingBlock);
        }

        public virtual bool TryDestroyCell(int toolLevel, Point3 cell, long newValue, bool noDrop, bool noParticleSystem,
            MovingBlock movingBlock = null, long? expectedValue = null) {
            long originalValue = Terrain.GetCellValue(cell);
            if (expectedValue is long expected && Terrain.ReplaceLight(expected, 0) != Terrain.ReplaceLight(originalValue, 0)) {
                return false;
            }
            int contents = Terrain.ExtractContents(originalValue);
            if (contents == BuiltInBlocks.Air) {
                return TryChangeCell(cell, newValue, movingBlock: movingBlock, expectedValue: originalValue);
            }

            Block block = RuntimeServices.BlockRegistry.Blocks[contents];
            List<BlockDropValue> drops = noDrop ? null : Interlocked.Exchange(ref m_dropValues, null) ?? [];
            try {
                bool showDebris = true;
                if (drops != null) {
                    block.GetDropValues(this, originalValue, newValue, toolLevel, drops, out showDebris);
                    PrepareDrops(cell, originalValue, ref newValue, drops);
                }

                // 方块被模组保留或已被其它操作替换时，不释放预先算出的掉落物。
                if (!TryChangeCell(cell, newValue, movingBlock: movingBlock, expectedValue: originalValue)) {
                    return false;
                }

                Vector3 worldPosition = (Vector3)cell;
                Vector3 center = worldPosition + new Vector3(0.5f);
                if (drops != null) {
                    foreach (BlockDropValue drop in drops) {
                        if (drop.Count > 0 && Terrain.ExtractContents(drop.Value) != BuiltInBlocks.Air) {
                            m_subsystemPickables.AddPickable(drop.Value, drop.Count, center, null, null);
                        }
                    }
                }
                if (showDebris && !noParticleSystem && m_subsystemViews.CalculateDistanceFromNearestView(worldPosition) < 16f) {
                    m_subsystemParticles.AddParticleSystem(block.CreateDebrisParticleSystem(this, center, originalValue, 1f));
                }
                return true;
            }
            finally {
                if (drops != null) {
                    drops.Clear();
                    Interlocked.CompareExchange(ref m_dropValues, drops, null);
                }
            }
        }

        void PrepareDrops(Point3 cell, long originalValue, ref long newValue, List<BlockDropValue> drops) {
            for (int i = 0; i < drops.Count; i++) {
                BlockDropValue drop = drops[i];
                if (drop.Count <= 0) {
                    continue;
                }
                foreach (SubsystemBlockBehavior behavior in m_subsystemBlockBehaviors.GetBlockBehaviors(Terrain.ExtractContents(drop.Value))) {
                    behavior.OnItemHarvested(cell.X, cell.Y, cell.Z, originalValue, ref drop, ref newValue);
                }
                drops[i] = drop;
            }
        }
    }
}
