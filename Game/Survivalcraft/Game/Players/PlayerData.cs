using System.Globalization;
using Engine;

using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    public partial class PlayerData : IDisposable {
        public enum SpawnMode {
            InitialIntro = 0,
            InitialNoIntro = 1,
            Respawn = 2
        }

        public static string fName = "PlayerData";

        public Project m_project;

        public SubsystemTerrain m_subsystemTerrain;

        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemSky m_subsystemSky;

        public SubsystemUpdate m_subsystemUpdate;

        public GameWidget m_gameWidget;

        public StateMachine m_stateMachine = new();

        public PlayerClass m_playerClass;

        public string m_name;

        public SpawnMode m_spawnMode;

        private double? m_playerDeathTime;

        private double m_loadingWaitStartTime;
        private long m_loadingLastPollTick;

        public double TerrainMaxWaitTime { get; set; } = 15;

        public SpawnDialog m_spawnDialog;

        public float m_progress;
        public int PlayerIndex { get; set; }
        public Guid MapPlayerId { get; set; }
        public int MapColorIndex { get; set; } = -1;
        public bool isSetStatus = false;

        public bool IsDead;

        public bool IsMainPlayer => (!NetworkManager.IsClientRunning && PlayerIndex == 0)
                || (NetworkManager.IsClientRunning && PlayerIndex == NetworkManager.PlayerIndex);

        public SubsystemGameWidgets SubsystemGameWidgets { get; set; }

        public SubsystemPlayers SubsystemPlayers { get; set; }

        public ComponentPlayer ComponentPlayer { get; set; }

        public Entity LastDeadPlayer { get; set; }

        public GameWidget GameWidget {
            get; set;
        }

        public Vector3 SpawnPosition { get; set; }

        public double FirstSpawnTime { get; set; }

        public double LastSpawnTime { get; set; }

        public int SpawnsCount { get; set; }

        public string Name {
            get => m_name;
            set {
                if (value != m_name) {
                    m_name = value;
                    IsDefaultName = false;
                }
            }
        }

        public bool IsDefaultName { get; set; }

        public PlayerClass PlayerClass {
            get => m_playerClass;
            set {
                if (SubsystemPlayers.PlayersData.Contains(this)) {
                    throw new InvalidOperationException(LanguageControl.Get(fName, 1));
                }
                m_playerClass = value;
            }
        }

        public float Level { get; set; }
        public bool readyToRestart;
        public bool ReduceLevelUponDeath = true;
        public string CharacterSkinName { get; set; }

        public WidgetInputDevice InputDevice { get; set; }

        public bool IsReadyForPlaying {
            get {
                if (m_stateMachine.CurrentState != "Playing") {
                    return m_stateMachine.CurrentState == "PlayerDead";
                }
                return true;
            }
        }

        public double m_initialSpawnWaitTime = 0;
        public double m_respawnWaitTime = 2.0;

        public bool IsTimeReadyToSpawn {
            get {
                if (m_spawnMode == SpawnMode.Respawn) {
                    return HasLoadingWaitReached(m_respawnWaitTime);
                }
                return HasLoadingWaitReached(m_initialSpawnWaitTime);
            }
        }

        public PlayerData() { }

        public PlayerData(Project project) {
            m_project = project;
            SubsystemPlayers = project.FindSubsystem<SubsystemPlayers>(throwOnError: true);
            SubsystemGameWidgets = project.FindSubsystem<SubsystemGameWidgets>(throwOnError: true);
            m_subsystemTerrain = project.FindSubsystem<SubsystemTerrain>(throwOnError: true);
            m_subsystemGameInfo = project.FindSubsystem<SubsystemGameInfo>(throwOnError: true);
            m_subsystemSky = project.FindSubsystem<SubsystemSky>(throwOnError: true);
            m_subsystemUpdate = project.FindSubsystem<SubsystemUpdate>(throwOnError: true);
            m_playerClass = PlayerClass.Male;
            Level = 1f;
            FirstSpawnTime = -1.0;
            LastSpawnTime = -1.0;
            RandomizeCharacterSkin();
            ResetName();
            InputDevice = WidgetInputDevice.None;
            InitializeLifecycle();
        }


        public virtual void RandomizeCharacterSkin() {
            CharacterSkinsManager.UpdateCharacterSkinsList();
            if (CharacterSkinsManager.UseEmptySkinAsDefault) {
                CharacterSkinName = "$Empty";
                return;
            }
            Random random = new();
            string[] array = CharacterSkinsManager.CharacterSkinsNames
                .Where(n => CharacterSkinsManager.IsBuiltIn(n) && CharacterSkinsManager.GetPlayerClass(n) == m_playerClass)
                .ToArray();
            string[] second = SubsystemPlayers.PlayersData.Select(pd => pd.CharacterSkinName).ToArray();
            string[] array2 = array.Except(second).ToArray();
            CharacterSkinName = array2.Length != 0 ? array2[random.Int(0, array2.Length - 1)] : array[random.Int(0, array.Length - 1)];
        }

        public virtual void ResetName() {
            m_name = CharacterSkinsManager.GetDisplayName(CharacterSkinName);
            IsDefaultName = true;
        }

        public static bool VerifyName(string name) => name.Length >= 1;

        public virtual void Update() {
            m_stateMachine.Update();
        }

        public void BeginLoadingWait() {
            m_loadingWaitStartTime = m_subsystemUpdate.ElapsedUpdateTime;
            m_loadingLastPollTick = m_subsystemUpdate.UpdateTick - 1;
        }

        public bool ShouldPollPeriodicState() {
            if (m_subsystemUpdate.UpdateTick == m_loadingLastPollTick) {
                return false;
            }
            m_loadingLastPollTick = m_subsystemUpdate.UpdateTick;
            return true;
        }

        public bool HasLoadingWaitReached(double seconds) =>
            seconds <= 0.0 || m_subsystemUpdate.ElapsedUpdateTime - m_loadingWaitStartTime >= seconds;

        internal bool HasDeathWaitReached => m_playerDeathTime is double deathTime
            && m_subsystemUpdate.ElapsedUpdateTime - deathTime >= 1.5;

        public virtual void Load(ValuesDictionary valuesDictionary) {
            SpawnPosition = valuesDictionary.GetValue("SpawnPosition", Vector3.Zero);
            FirstSpawnTime = valuesDictionary.GetValue("FirstSpawnTime", 0.0);
            LastSpawnTime = valuesDictionary.GetValue("LastSpawnTime", 0.0);
            SpawnsCount = valuesDictionary.GetValue("SpawnsCount", 0);
            Name = valuesDictionary.GetValue("Name", "Walter");
            PlayerClass = valuesDictionary.GetValue("PlayerClass", PlayerClass.Male);
            Level = valuesDictionary.GetValue("Level", 1f);
            CharacterSkinName = valuesDictionary.GetValue("CharacterSkinName", CharacterSkinsManager.CharacterSkinsNames[0]);
            InputDevice = valuesDictionary.GetValue("InputDevice", InputDevice);
            PlayerIndex = valuesDictionary.GetValue("PlayerIndex", -1);
            MapPlayerId = valuesDictionary.GetValue("MapPlayerId", Guid.Empty);
            MapColorIndex = valuesDictionary.GetValue("MapColorIndex", -1);
        }

        public virtual void Save(ValuesDictionary valuesDictionary) {
            valuesDictionary.SetValue("SpawnPosition", SpawnPosition);
            valuesDictionary.SetValue("FirstSpawnTime", FirstSpawnTime);
            valuesDictionary.SetValue("LastSpawnTime", LastSpawnTime);
            valuesDictionary.SetValue("SpawnsCount", SpawnsCount);
            valuesDictionary.SetValue("Name", Name);
            valuesDictionary.SetValue("PlayerClass", PlayerClass);
            valuesDictionary.SetValue("Level", Level);
            valuesDictionary.SetValue("CharacterSkinName", CharacterSkinName);
            valuesDictionary.SetValue("InputDevice", InputDevice);
            valuesDictionary.SetValue("PlayerIndex", PlayerIndex);
            if (MapPlayerId != Guid.Empty) {
                valuesDictionary.SetValue("MapPlayerId", MapPlayerId);
            }
            valuesDictionary.SetValue("MapColorIndex", MapColorIndex);
        }

        public void WaitEntityAdded() {
            m_stateMachine.TransitionTo("WaitForPlayerEntity");
        }

        public virtual void OnEntityAdded(Entity entity) {
            ComponentPlayer componentPlayer = entity.FindComponent<ComponentPlayer>();
            if (componentPlayer != null && componentPlayer.PlayerData == this) {
                // 同一个玩家实体只应绑定一次 ComponentPlayer，这里防御重复的 OnEntityAdded 回调。
                // 如果已经绑定了别的 ComponentPlayer，说明同步流程出现异常，直接抛错。
                if (ComponentPlayer != null && ComponentPlayer != componentPlayer) {
                    throw new InvalidOperationException(string.Format(LanguageControl.Get(fName, 10), PlayerIndex));
                }
                ComponentPlayer = componentPlayer;
                GameWidget.ActiveCamera = GameWidget.FindCamera<FppCamera>();
                GameWidget.Target = componentPlayer;
                if (FirstSpawnTime < 0.0) {
                    FirstSpawnTime = m_subsystemGameInfo.TotalElapsedGameTime;
                }
            }
        }

        public virtual void OnEntityRemoved(Entity entity) {
            if (ComponentPlayer != null && entity == ComponentPlayer.Entity) {
                ComponentPlayer = null;
                m_playerDeathTime = null;
            }
        }

        public virtual Vector3 FindIntroSpawnPosition(Vector2 desiredSpawnPosition) {
            Vector2 vector = Vector2.Zero;
            float num = float.MinValue;
            for (int i = -30; i <= 30; i += 2) {
                for (int j = -30; j <= 30; j += 2) {
                    int num2 = Terrain.ToCell(desiredSpawnPosition.X) + i;
                    int num3 = Terrain.ToCell(desiredSpawnPosition.Y) + j;
                    float num4 = ScoreIntroSpawnPosition(desiredSpawnPosition, num2, num3);
                    if (num4 > num) {
                        num = num4;
                        vector = new Vector2(num2, num3);
                    }
                }
            }
            float num5 = m_subsystemTerrain.Terrain.CalculateTopmostCellHeight(Terrain.ToCell(vector.X), Terrain.ToCell(vector.Y)) + 1;
            return new Vector3(vector.X + 0.5f, num5 + 0.01f, vector.Y + 0.5f);
        }

        public virtual Vector3 FindNoIntroSpawnPosition(Vector3 desiredSpawnPosition, bool respawn) {
            Vector3 vector = Vector3.Zero;
            float num = float.MinValue;
            for (int i = -8; i <= 8; i++) {
                for (int j = -8; j <= 8; j++) {
                    for (int k = -8; k <= 8; k++) {
                        int num2 = Terrain.ToCell(desiredSpawnPosition.X) + i;
                        int num3 = Terrain.ToCell(desiredSpawnPosition.Y) + j;
                        int num4 = Terrain.ToCell(desiredSpawnPosition.Z) + k;
                        float num5 = ScoreNoIntroSpawnPosition(desiredSpawnPosition, num2, num3, num4);
                        if (num5 > num) {
                            num = num5;
                            vector = new Vector3(num2, num3, num4);
                        }
                    }
                }
            }
            return new Vector3(vector.X + 0.5f, vector.Y + 0.01f, vector.Z + 0.5f);
        }

        public virtual float ScoreIntroSpawnPosition(Vector2 desiredSpawnPosition, int x, int z) {
            float num = -0.01f * Vector2.Distance(new Vector2(x, z), desiredSpawnPosition);
            int num2 = m_subsystemTerrain.Terrain.CalculateTopmostCellHeight(x, z);
            if (num2 < 64
                || num2 > 85) {
                num -= 5f;
            }
            if (m_subsystemTerrain.Terrain.GetSeasonalTemperature(x, z) < 8) {
                num -= 5f;
            }
            long cellValue = m_subsystemTerrain.Terrain.GetCellValue(x, num2, z);
            if (m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(cellValue)].IsTransparent_(cellValue)) {
                num -= 5f;
            }
            for (int i = x - 1; i <= x + 1; i++) {
                for (int j = z - 1; j <= z + 1; j++) {
                    if (m_subsystemTerrain.Terrain.GetCellContents(i, num2 + 2, j) != BuiltInBlocks.Air) {
                        num -= 1f;
                    }
                }
            }
            Vector2 vector = ComponentIntro.FindOceanDirection(m_subsystemTerrain.TerrainContentsGenerator, new Vector2(x, z));
            Vector3 vector2 = new(x, num2 + 1.5f, z);
            for (int k = -1; k <= 1; k++) {
                Vector3 end = vector2 + new Vector3(30f * vector.X, 5f * k, 30f * vector.Y);
                TerrainRaycastResult? terrainRaycastResult = m_subsystemTerrain.Raycast(
                    vector2,
                    end,
                    false,
                    true,
                    (value, _) => Terrain.ExtractContents(value) != BuiltInBlocks.Air
                );
                if (terrainRaycastResult.HasValue) {
                    CellFace cellFace = terrainRaycastResult.Value.CellFace;
                    int cellContents2 = m_subsystemTerrain.Terrain.GetCellContents(cellFace.X, cellFace.Y, cellFace.Z);
                    if (cellContents2 != m_subsystemTerrain.RuntimeServices.BlockRegistry.BuiltIn.Water
                        && cellContents2 != BuiltInBlocks.Air) {
                        num -= 2f;
                    }
                }
            }
            return num;
        }

        public virtual float ScoreNoIntroSpawnPosition(Vector3 desiredSpawnPosition, int x, int y, int z) {
            float num = -0.01f * Vector3.Distance(new Vector3(x, y, z), desiredSpawnPosition);
            if (y < 1
                || y >= 255) {
                num -= 100f;
            }
            long objvalue = m_subsystemTerrain.Terrain.GetCellValue(x, y - 1, z);
            long blockvalue = m_subsystemTerrain.Terrain.GetCellValue(x, y, z);
            long block2value = m_subsystemTerrain.Terrain.GetCellValue(x, y + 1, z);
            Block obj = m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(objvalue)];
            Block block = m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(blockvalue)];
            Block block2 = m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(block2value)];
            if (obj.IsTransparent_(objvalue)) {
                num -= 10f;
            }
            if (!obj.IsCollidable_(objvalue)) {
                num -= 10f;
            }
            if (block.IsCollidable_(blockvalue)) {
                num -= 10f;
            }
            if (block2.IsCollidable_(block2value)) {
                num -= 10f;
            }
            foreach (PlayerData playersDatum in SubsystemPlayers.PlayersData) {
                if (playersDatum != this
                    && Vector3.DistanceSquared(playersDatum.SpawnPosition, new Vector3(x, y, z)) < MathUtils.Sqr(2)) {
                    num -= 1f;
                }
            }
            return num;
        }

        public virtual bool CheckIsPointInWater(Point3 p) {
            for (int i = p.X - 1; i < p.X + 1; i++) {
                for (int j = p.Z - 1; j < p.Z + 1; j++) {
                    for (int num = p.Y; num > 0; num--) {
                        long cellValue = m_subsystemTerrain.Terrain.GetCellValue(p.X, num, p.Z);
                        Block block = m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(cellValue)];
                        if (block.IsCollidable_(cellValue)) {
                            return false;
                        }
                        if (block is WaterBlock) {
                            break;
                        }
                    }
                }
            }
            return true;
        }

        public virtual void SpawnPlayer(Vector3 position, SpawnMode spawnMode) {
            bool respawn = spawnMode == SpawnMode.Respawn;
            PlayerStartLoadouts loadouts = SubsystemPlayers.StartLoadouts;
            ValuesDictionary clothes = loadouts.CreateClothes(PlayerClass, CharacterSkinName, respawn);
            ValuesDictionary inventory = loadouts.CreateInventory(m_subsystemGameInfo.WorldSettings.GameMode, respawn);
            if (LastDeadPlayer != null) {
                m_project.RemoveEntity(LastDeadPlayer, false);
            }
            m_playerDeathTime = null;
            ComponentMount componentMount = null;
            if (!respawn
                && CheckIsPointInWater(Terrain.ToCell(position))) {
                Entity entity = DatabaseManager.CreateEntity(m_project, "Boat", true);
                entity.FindComponent<ComponentBody>(true).Position = position;
                entity.FindComponent<ComponentBody>(true).Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathUtils.DegToRad(45f));
                componentMount = entity.FindComponent<ComponentMount>(true);
                m_project.AddEntity(entity);
                position.Y += entity.FindComponent<ComponentBody>(true).BoxSize.Y;
            }
            ValuesDictionary overrides = new() {
                { "Player", new ValuesDictionary { { "PlayerIndex", PlayerIndex } } },
                { "Intro", new ValuesDictionary { { "PlayIntro", spawnMode == SpawnMode.InitialIntro } } },
                { "Clothing", new ValuesDictionary { { "Clothes", clothes } } },
                { "Inventory", new ValuesDictionary { { "Slots", inventory } } }
            };
            Vector2 v = ComponentIntro.FindOceanDirection(m_subsystemTerrain.TerrainContentsGenerator, position.XZ);
            string entityTemplateName = PlayerClass == PlayerClass.Male ? "MalePlayer" : "FemalePlayer";
            Entity entity2 = DatabaseManager.CreateEntity(m_project, entityTemplateName, overrides, true);
            entity2.FindComponent<ComponentBody>(true).Position = position;
            entity2.FindComponent<ComponentBody>(true).Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Vector2.Angle(v, -Vector2.UnitY));
            m_project.AddEntity(entity2);
            if (componentMount != null) {
                entity2.FindComponent<ComponentRider>(true).StartMounting(componentMount);
            }
            LastSpawnTime = m_subsystemGameInfo.TotalElapsedGameTime;
            ++SpawnsCount;
            ModsManager.HookAction(
                "OnPlayerSpawned",
                modLoader => {
                    modLoader.OnPlayerSpawned(spawnMode, entity2.FindComponent<ComponentPlayer>(), position);
                    return false;
                }
            );
            LastDeadPlayer = null;
        }

        public virtual string GetEntityTemplateName() {
            if (PlayerClass != 0) {
                return "FemalePlayer";
            }
            return "MalePlayer";
        }

        public virtual void UpdateSpawnDialog(string largeMessage, string smallMessage, float progress, bool resetProgress) {
            if (resetProgress) {
                m_progress = 0f;
            }
            m_progress = MathUtils.Max(progress, m_progress);
            if (m_spawnDialog == null) {
                m_spawnDialog = new SpawnDialog();
                DialogsManager.ShowDialog(GameWidget.GuiWidget, m_spawnDialog);
            }
            m_spawnDialog.TimeOfYear = m_subsystemGameInfo.WorldSettings.TimeOfYear;
            if (largeMessage != null) {
                m_spawnDialog.LargeMessage = largeMessage;
            }
            if (smallMessage != null) {
                m_spawnDialog.SmallMessage = smallMessage;
            }
            m_spawnDialog.Progress = m_progress;
        }

        public virtual void HideSpawnDialog() {
            if (m_spawnDialog != null) {
                DialogsManager.HideDialog(m_spawnDialog);
                m_spawnDialog = null;
            }
        }

        internal static string MakeClothingValue(int clothingBlockId, int index, int color) => Terrain
            .MakeBlockValue(clothingBlockId, 0, ClothingBlock.SetClothingIndex(ClothingBlock.SetClothingColor(0, color), index))
            .ToString(CultureInfo.InvariantCulture);
    }
}


