using Engine;
using Engine.Voxels;

namespace Game {
    public partial class SubsystemTerrain {
        readonly Lock m_modifiedCellsLock = new();
        readonly HashSet<Point3> m_modifiedCells = [];
        readonly List<BlockDropValue> m_dropValues = [];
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
            bool pass = false;
            ModsManager.HookAction(
                "TerrainChangeCell",
                loader => {
                    // ReSharper disable AccessToModifiedClosure
                    loader.TerrainChangeCell(this, x, y, z, value, out bool Skip);
                    // ReSharper restore AccessToModifiedClosure
                    pass |= Skip;
                    return false;
                }
            );
            if (pass) {
                return;
            }
            if (!Terrain.IsCellValid(x, y, z)) {
                return;
            }
            TerrainColumn chunkAtCell = Terrain.GetColumnAtCell(x, z);
            if (chunkAtCell == null) {
                return;
            }
            long cellValueFast;
            lock (chunkAtCell.SectionMutationLock) {
                uint section = 1u << (y >> VoxelChunk.SizeBits);
                bool isClient = NetworkManager.IsClientRunning;
                if ((chunkAtCell.UsesLocalSectionStreaming && (chunkAtCell.ResidentSectionMask & section) == 0)
                    || (isClient && (chunkAtCell.NetworkSectionMask & section) == 0)) {
                    return;
                }
                int localX = x & TerrainColumn.SizeMinusOne;
                int localZ = z & TerrainColumn.SizeMinusOne;
                cellValueFast = Terrain.ReplaceLight(chunkAtCell.GetCellValueFast(localX, y, localZ), 0);
                value = Terrain.ReplaceLight(value, 0);
                if (value == cellValueFast) {
                    return;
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
            RecordModifiedCell(new Point3(x, y, z));
            try {
                ChangeCellToBehavior(x, y, z, cellValueFast, value, movingBlock);
            }
            catch (Exception e) {
                Log.Error($"Block behavior on terrain change execute error: {e}");
            }
            if (!fromNetwork) ModsManager.HookAction("OnNetworkTerrainCellChanged", loader => loader.OnNetworkTerrainCellChanged(this, x, y, z, value));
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

        public virtual void DestroyCell(int toolLevel,
            int x,
            int y,
            int z,
            long newValue,
            bool noDrop,
            bool noParticleSystem,
            MovingBlock movingBlock = null) {
            long cellValue = Terrain.GetCellValue(x, y, z);
            int num = Terrain.ExtractContents(cellValue);
            Block block = RuntimeServices.BlockRegistry.Blocks[num];
            if (num != BuiltInBlocks.Air) {
                bool showDebris = true;
                if (!noDrop) {
                    m_dropValues.Clear();
                    block.GetDropValues(this, cellValue, newValue, toolLevel, m_dropValues, out showDebris);
                    for (int i = 0; i < m_dropValues.Count; i++) {
                        BlockDropValue dropValue = m_dropValues[i];
                        if (dropValue.Count > 0) {
                            SubsystemBlockBehavior[] blockBehaviors =
                                m_subsystemBlockBehaviors.GetBlockBehaviors(Terrain.ExtractContents(dropValue.Value));
                            for (int j = 0; j < blockBehaviors.Length; j++) {
                                blockBehaviors[j].OnItemHarvested(x, y, z, cellValue, ref dropValue, ref newValue);
                            }
                            if (dropValue.Count > 0
                                && Terrain.ExtractContents(dropValue.Value) != BuiltInBlocks.Air) {
                                Vector3 position = new Vector3(x, y, z) + new Vector3(0.5f);
                                m_subsystemPickables.AddPickable(dropValue.Value, dropValue.Count, position, null, null);
                            }
                        }
                    }
                }
                if (showDebris
                    && !noParticleSystem
                    && m_subsystemViews.CalculateDistanceFromNearestView(new Vector3(x, y, z)) < 16f) {
                    m_subsystemParticles.AddParticleSystem(
                        block.CreateDebrisParticleSystem(this, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), cellValue, 1f)
                    );
                }
            }
            ChangeCell(x, y, z, newValue, true, movingBlock);
        }
    }
}
