using Engine;
using Engine.Voxels;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Terrain")]
    public class SubsystemTerrain : Subsystem, IDrawable, IUpdateable {
        internal GameRuntimeServices RuntimeServices { get; private set; } = GameRuntimeServices.Application;

        public static bool TerrainRenderingEnabled = true;
        public static bool TerrainUpdaterEnabled = true;

        public Dictionary<Point3, bool> m_modifiedCells = [];

        public DynamicArray<Point3> m_modifiedList = [];

        public static Point3[] m_neighborOffsets = [
            new(0, 0, 0),
            new(-1, 0, 0),
            new(1, 0, 0),
            new(0, -1, 0),
            new(0, 1, 0),
            new(0, 0, -1),
            new(0, 0, 1)
        ];

        public SubsystemSky m_subsystemsky;

        public SubsystemTime m_subsystemTime;

        public SubsystemTimeOfDay m_subsystemTimeOfDay;

        public SubsystemGameWidgets m_subsystemViews;

        public SubsystemParticles m_subsystemParticles;

        public SubsystemPickables m_subsystemPickables;

        public SubsystemBlockBehaviors m_subsystemBlockBehaviors;

        public List<BlockDropValue> m_dropValues = [];

        public static int[] m_drawOrders = [0, 100];

        public virtual SubsystemGameInfo SubsystemGameInfo { get; set; }

        public virtual SubsystemAnimatedTextures SubsystemAnimatedTextures { get; set; }

        public virtual SubsystemFurnitureBlockBehavior SubsystemFurnitureBlockBehavior { get; set; }

        public virtual SubsystemPalette SubsystemPalette { get; set; }

        public virtual Terrain Terrain { get; set; }

        public virtual TerrainUpdater TerrainUpdater { get; set; }

        public virtual TerrainRenderer TerrainRenderer { get; set; }

        public virtual TerrainStore TerrainSerializer { get; set; }

        public ITerrainContentsGenerator TerrainContentsGenerator { get; private set; }

        public virtual BlockGeometryGenerator BlockGeometryGenerator { get; set; }

        public int[] DrawOrders => m_drawOrders;

        public UpdateOrder UpdateOrder => UpdateOrder.Terrain;

        public virtual void ProcessModifiedCells() {
            m_modifiedList.Clear();
            foreach (Point3 key in m_modifiedCells.Keys) {
                m_modifiedList.Add(key);
            }
            m_modifiedCells.Clear();
            for (int i = 0; i < m_modifiedList.Count; i++) {
                Point3 point = m_modifiedList.Array[i];
                for (int j = 0; j < m_neighborOffsets.Length; j++) {
                    Point3 point2 = m_neighborOffsets[j];
                    long cellValue = Terrain.GetCellValue(point.X + point2.X, point.Y + point2.Y, point.Z + point2.Z);
                    SubsystemBlockBehavior[] blockBehaviors = m_subsystemBlockBehaviors.GetBlockBehaviors(Terrain.ExtractContents(cellValue));
                    for (int k = 0; k < blockBehaviors.Length; k++) {
                        blockBehaviors[k]
                            .OnNeighborBlockChanged(point.X + point2.X, point.Y + point2.Y, point.Z + point2.Z, point.X, point.Y, point.Z);
                    }
                }
            }
        }

        public virtual TerrainRaycastResult? Raycast(Vector3 start,
            Vector3 end,
            bool useInteractionBoxes,
            bool skipAirBlocks,
            Func<long, float, bool> action) {
            TryRaycastCore(Terrain, RuntimeServices.BlockRegistry, this, start, end, useInteractionBoxes, skipAirBlocks, action,
                forMotion: false, out TerrainRaycastResult? hit);
            return hit;
        }

        // 用于脱离项目的射线查询。依赖游戏子系统的方块需要实例入口。
        public static TerrainRaycastResult? Raycast(Terrain terrain,
            Vector3 start,
            Vector3 end,
            bool useInteractionBoxes,
            bool skipAirBlocks,
            Func<long, float, bool> action) {
            TryRaycastCore(terrain, GameRuntimeServices.Application.BlockRegistry, null, start, end, useInteractionBoxes, skipAirBlocks, action,
                forMotion: false, out TerrainRaycastResult? hit);
            return hit;
        }

        // 运动射线可使用已驻留的区块。遇到缺失区块时返回 false，让调用方等待加载。
        internal bool TryRaycastCollision(Vector3 start, Vector3 end, out TerrainRaycastResult? hit) =>
            TryRaycastCore(Terrain, RuntimeServices.BlockRegistry, this, start, end, useInteractionBoxes: false, skipAirBlocks: true, action: null,
                forMotion: true, out hit);

        internal static bool TryRaycastCollision(Terrain terrain, Vector3 start, Vector3 end, out TerrainRaycastResult? hit) =>
            TryRaycastCore(terrain, GameRuntimeServices.Application.BlockRegistry, null, start, end,
                useInteractionBoxes: false, skipAirBlocks: true, action: null, forMotion: true, out hit);

        static bool TryRaycastCore(Terrain terrain,
            BlockRegistrySnapshot registry,
            SubsystemTerrain subsystem,
            Vector3 start,
            Vector3 end,
            bool useInteractionBoxes,
            bool skipAirBlocks,
            Func<long, float, bool> action,
            bool forMotion,
            out TerrainRaycastResult? hit) {
            hit = null;
            VoxelRayTraversal traversal = new(start, end, maximumDistance: 1000f);
            Ray3 ray = traversal.Ray;
            TerrainUpdater updater = subsystem?.TerrainUpdater;
            Point3? lastSection = null;
            while (traversal.MoveNext()) {
                Point3 cell = traversal.Cell;
                if (updater != null && Terrain.WorldHeight.ContainsCell(cell.Y)) {
                    Point3 section = VoxelChunk.GetChunkCoordinates(cell);
                    if (section != lastSection) {
                        bool ready = forMotion ? updater.IsCollisionSectionLoaded(section) : updater.IsLocalSectionLoaded(section);
                        if (!ready) {
                            return false;
                        }
                        lastSection = section;
                    }
                }
                long value = terrain.GetCellValue(cell.X, cell.Y, cell.Z);
                int contents = Terrain.ExtractContents(value);
                if (skipAirBlocks && contents == BuiltInBlocks.Air) {
                    continue;
                }

                Ray3 localRay = new(ray.Position - (Vector3)cell, ray.Direction);
                float? distance = BlockCollision.Raycast(registry.Blocks[contents], localRay, subsystem, value,
                    useInteractionBoxes, out int boxIndex, out BoundingBox box);
                if (distance is not float hitDistance || !(hitDistance <= traversal.Length) || (action != null && !action(value, hitDistance))) {
                    continue;
                }

                if (forMotion && !registry.Blocks[contents].IsCollidable_(value)) {
                    continue;
                }
                Vector3 localHit = localRay.Position + ray.Direction * hitDistance;
                hit = new TerrainRaycastResult {
                    Ray = ray,
                    Value = value,
                    CellFace = new CellFace(cell, GetHitFace(localHit, box)),
                    CollisionBoxIndex = boxIndex,
                    Distance = hitDistance
                };
                return true;
            }
            return true;
        }

        static int GetHitFace(Vector3 point, BoundingBox box) {
            float nearest = MathF.Abs(point.X - box.Min.X);
            int face = 3;
            CheckFace(point.X - box.Max.X, 1);
            CheckFace(point.Y - box.Min.Y, 5);
            CheckFace(point.Y - box.Max.Y, 4);
            CheckFace(point.Z - box.Min.Z, 2);
            CheckFace(point.Z - box.Max.Z, 0);
            return face;

            void CheckFace(float offset, int candidate) {
                float distance = MathF.Abs(offset);
                if (distance < nearest) {
                    nearest = distance;
                    face = candidate;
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
            m_modifiedCells[new Point3(x, y, z)] = true;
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

        public virtual void Draw(Camera camera, int drawOrder) {
            if (TerrainRenderingEnabled) {
                if (drawOrder == DrawOrders[0]) {
                    TerrainUpdater.PrepareForDrawing(camera);
                    TerrainRenderer.PrepareForDrawing(camera);
                    TerrainRenderer.DrawOpaque(camera);
                    TerrainRenderer.DrawAlphaTested(camera);
                }
                else if (drawOrder == m_drawOrders[1]) {
                    TerrainRenderer.DrawTransparent(camera);
                }
            }
            ModsManager.HookAction(
                "OnTerrainDraw",
                loader => {
                    loader.OnTerrainDraw(this, camera, drawOrder);
                    return false;
                }
            );
        }

        public virtual void Update(float dt) {
            if (TerrainUpdaterEnabled) {
                TerrainUpdater.Update();
                ProcessModifiedCells();
            }
        }

        public override void BindDependencies() => RuntimeServices = GameRuntimeServices.ForProject(Project);

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemViews = Project.FindSubsystem<SubsystemGameWidgets>(true);
            SubsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemParticles = Project.FindSubsystem<SubsystemParticles>(true);
            m_subsystemPickables = Project.FindSubsystem<SubsystemPickables>(true);
            m_subsystemBlockBehaviors = Project.FindSubsystem<SubsystemBlockBehaviors>(true);
            SubsystemAnimatedTextures = Project.FindSubsystem<SubsystemAnimatedTextures>(true);
            SubsystemFurnitureBlockBehavior = Project.FindSubsystem<SubsystemFurnitureBlockBehavior>(true);
            m_subsystemsky = Project.FindSubsystem<SubsystemSky>();
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>();
            m_subsystemTimeOfDay = Project.FindSubsystem<SubsystemTimeOfDay>();
            SubsystemPalette = Project.FindSubsystem<SubsystemPalette>(true);
            Terrain terrain = new Terrain();
            ModsManager.HookAction(
                "OnTerrainCreated",
                loader => {
                    loader.OnTerrainCreated(this, ref terrain);
                    return false;
                }
            );
            Terrain = terrain;
            TerrainRenderer = new TerrainRenderer(this);
            TerrainUpdater = new TerrainUpdater(this);
            if (!NetworkManager.IsClientRunning) {
                TerrainSerializer = new TerrainStore(SubsystemGameInfo.DirectoryName);
            }
            else {
                TerrainSerializer = NetworkManager.CreateTerrainSerializerNet() ?? new TerrainStore(SubsystemGameInfo.DirectoryName);
            }
            TerrainSerializer.LoadFailed += GameManager.OnTerrainLoadFailed;
            SubsystemElectricity subsystemElectricity = Project.FindSubsystem<SubsystemElectricity>(true);
            SubsystemMetersBlockBehavior subsystemMetersBlockBehavior = Project.FindSubsystem<SubsystemMetersBlockBehavior>(true);
            BlockGeometryGenerator blockGeometryGenerator = null;
            ModsManager.HookAction(
                "OnBlockGeometryGeneratorCreated",
                loader => {
                    loader.OnBlockGeometryGeneratorCreated(
                        this,
                        Terrain,
                        subsystemElectricity,
                        SubsystemFurnitureBlockBehavior,
                        subsystemMetersBlockBehavior,
                        SubsystemPalette,
                        ref blockGeometryGenerator
                    );
                    return false;
                }
            );
            BlockGeometryGenerator = blockGeometryGenerator ?? new BlockGeometryGenerator(
                Terrain,
                this,
                subsystemElectricity,
                SubsystemFurnitureBlockBehavior,
                subsystemMetersBlockBehavior,
                SubsystemPalette
            );
            TerrainGenerationMode terrainGenerationMode = SubsystemGameInfo.WorldSettings.TerrainGenerationMode;
            ITerrainContentsGenerator customTerrainGenerator = null;
            ModsManager.HookAction(nameof(ModLoader.CreateTerrainContentsGenerator), loader => {
                ITerrainContentsGenerator candidate = loader.CreateTerrainContentsGenerator(this, terrainGenerationMode);
                if (candidate == null) {
                    return false;
                }
                if (candidate is not (ISectionTerrainContentsGenerator or IColumnTerrainContentsGenerator)) {
                    throw new InvalidOperationException("地形生成器必须声明按分段或整列生成。");
                }
                customTerrainGenerator = candidate;
                return true;
            });
            TerrainContentsGenerator = customTerrainGenerator
                ?? (terrainGenerationMode is TerrainGenerationMode.FlatContinent or TerrainGenerationMode.FlatIsland
                    ? new FlatTerrainGenerator(this)
                    : new StandardTerrainGenerator(this));
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            ModsManager.HookAction(
                "BeforeTerrainSave",
                loader => {
                    loader.BeforeTerrainSave(this);
                    return false;
                }
            );
            const int firstSaveLocation = -1000000;
            int nextSaveLocation = firstSaveLocation;
            try {
                AddDeterministicSaveUpdateLocations(ref nextSaveLocation);
                TerrainUpdater.UpdateFullySynchronously();
                TerrainUpdater.UpdateEvent.WaitOne();
                try {
                    foreach (TerrainColumn chunk in Terrain.AllocatedColumns) {
                        TerrainSerializer.SaveChunk(chunk);
                    }
                }
                finally {
                    TerrainUpdater.UpdateEvent.Set();
                }
            }
            finally {
                // 用于存档的更新位置只在本次保存期间保留，避免远处区块常驻。
                for (int locationIndex = firstSaveLocation; locationIndex < nextSaveLocation; locationIndex++) {
                    TerrainUpdater.RemoveUpdateLocation(locationIndex);
                }
            }
        }

        void AddDeterministicSaveUpdateLocations(ref int locationIndex) {
            SubsystemPlayers subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>();
            if (subsystemPlayers == null) {
                return;
            }
            TerrainUpdater.SetUpdateLocation(locationIndex++, subsystemPlayers.GlobalSpawnPosition, 0f, 96f);
            foreach (PlayerData playerData in subsystemPlayers.PlayersData.OrderBy(playerData => playerData.PlayerIndex)) {
                TerrainUpdater.SetUpdateLocation(locationIndex++, playerData.SpawnPosition, 0f, 96f);
                Vector3 position = playerData.ComponentPlayer?.ComponentBody.Position ?? playerData.SpawnPosition;
                TerrainUpdater.SetUpdateLocation(locationIndex++, position, 0f, 96f);
            }
        }

        public override void Dispose() {
            TerrainRenderer.Dispose();
            TerrainUpdater.Dispose();
            TerrainSerializer.LoadFailed -= GameManager.OnTerrainLoadFailed;
            TerrainSerializer.Dispose();
            Terrain.Dispose();
        }
    }
}


