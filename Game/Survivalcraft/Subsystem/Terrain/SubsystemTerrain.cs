using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Terrain")]
    public partial class SubsystemTerrain : Subsystem, IDrawable, IUpdateable {
        internal GameRuntimeServices RuntimeServices { get; private set; } = GameRuntimeServices.Application;

        public static bool TerrainRenderingEnabled = true;
        public static bool TerrainUpdaterEnabled = true;

        public SubsystemSky m_subsystemsky;

        public SubsystemTime m_subsystemTime;

        public SubsystemTimeOfDay m_subsystemTimeOfDay;

        public SubsystemGameWidgets m_subsystemViews;

        public SubsystemParticles m_subsystemParticles;

        public SubsystemPickables m_subsystemPickables;

        public SubsystemBlockBehaviors m_subsystemBlockBehaviors;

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


