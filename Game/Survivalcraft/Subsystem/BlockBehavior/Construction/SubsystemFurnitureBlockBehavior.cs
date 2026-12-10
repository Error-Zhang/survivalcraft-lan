using System.Globalization;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Serialization;

using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("FurnitureBlockBehavior")]
    public class SubsystemFurnitureBlockBehavior : SubsystemBlockBehavior {
        public const int MaxFurnitureSetNameLength = 64;

        // Limit the synchronous terrain scan without changing the furniture design format.
        private const int MaxHammerScanBlocks = 4096;
        private const int GroundProbeRadius = 4;
        private const double HammerConfirmationSeconds = 3.0;
        private const int TerrainLoadingMessage = 10;

        private sealed record HammerConfirmation(CellFace Target, long Value, double Time);

        private readonly ConditionalWeakTable<ComponentMiner, HammerConfirmation> m_hammerConfirmations = new();

        public SubsystemAudio m_subsystemAudio;

        public SubsystemSoundMaterials m_subsystemSoundMaterials;

        public SubsystemItemsScanner m_subsystemItemsScanner;

        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemPickables m_subsystemPickables;

        public SubsystemParticles m_subsystemParticles;
        public static string fName = "SubsystemFurnitureBlockBehavior";

        readonly List<FurnitureSet> m_furnitureSets = [];
        readonly ReadOnlyList<FurnitureSet> m_furnitureSetsView;

        readonly FurnitureDesign[] m_furnitureDesigns = new FurnitureDesign[FurnitureDesign.maxDesign];

        readonly Dictionary<Point3, List<FireParticleSystem>> m_particleSystemsByCell = [];

        public ReadOnlyList<FurnitureSet> FurnitureSets => m_furnitureSetsView;

        public SubsystemFurnitureBlockBehavior() {
            m_furnitureSetsView = new(m_furnitureSets);
        }

        public FurnitureDesign GetDesign(int index) {
            if (index < 0
                || index >= m_furnitureDesigns.Length) {
                return null;
            }
            return m_furnitureDesigns[index];
        }

        public FurnitureDesign FindMatchingDesign(FurnitureDesign design) {
            for (int i = 0; i < m_furnitureDesigns.Length; i++) {
                if (m_furnitureDesigns[i] != null
                    && m_furnitureDesigns[i].Compare(design)) {
                    return m_furnitureDesigns[i];
                }
            }
            return null;
        }

        public FurnitureDesign FindMatchingDesignChain(FurnitureDesign design) {
            FurnitureDesign furnitureDesign = FindMatchingDesign(design);
            if (furnitureDesign != null
                && design.CompareChain(furnitureDesign)) {
                return furnitureDesign;
            }
            return null;
        }

        public FurnitureDesign TryAddDesign(FurnitureDesign design) {
            for (int i = 0; i < m_furnitureDesigns.Length; i++) {
                if (m_furnitureDesigns[i] != null
                    && m_furnitureDesigns[i].Compare(design)) {
                    return m_furnitureDesigns[i];
                }
            }
            for (int j = 0; j < m_furnitureDesigns.Length; j++) {
                if (m_furnitureDesigns[j] == null) {
                    AddDesign(j, design);
                    return design;
                }
            }
            GarbageCollectDesigns();
            for (int k = 0; k < m_furnitureDesigns.Length; k++) {
                if (m_furnitureDesigns[k] == null) {
                    AddDesign(k, design);
                    return design;
                }
            }
            return null;
        }

        public FurnitureDesign TryAddDesignChain(FurnitureDesign design, bool garbageCollectIfNeeded) {
            FurnitureDesign furnitureDesign = FindMatchingDesignChain(design);
            if (furnitureDesign != null) {
                return furnitureDesign;
            }
            List<FurnitureDesign> list = design.ListChain();
            if (garbageCollectIfNeeded && m_furnitureDesigns.Count(d => d == null) < list.Count) {
                GarbageCollectDesigns();
            }
            if (m_furnitureDesigns.Count(d => d == null) < list.Count) {
                return null;
            }
            int num = 0;
            for (int i = 0; i < m_furnitureDesigns.Length; i++) {
                if (num >= list.Count) {
                    break;
                }
                if (m_furnitureDesigns[i] == null) {
                    AddDesign(i, list[num]);
                    num++;
                }
            }
            if (num != list.Count) {
                throw new InvalidOperationException("public error.");
            }
            return design;
        }

        public bool CanCraftFurnitureWithHammer => m_subsystemGameInfo.WorldSettings.Rules.GameMode == GameMode.Creative;

        public void ScanDesign(CellFace start, Vector3 direction, ComponentMiner componentMiner) {
            if (!CanCraftFurnitureWithHammer) {
                return;
            }
            FurnitureDesign design;
            FurnitureDesign furnitureDesign = null;
            Dictionary<Point3, long> valuesDictionary = new();
            if (!SubsystemTerrain.TerrainUpdater.TryGetResidentCell(start.Point, out long startValue)) {
                componentMiner.ComponentPlayer?.ComponentGui.DisplaySmallMessage(LanguageControl.Get(fName, TerrainLoadingMessage), Color.White, true, false);
                return;
            }
            int num = Terrain.ExtractContents(startValue);
            double now = Time.RealTime;
            bool confirmed = ConsumeHammerConfirmation(componentMiner, start, startValue, now);
            bool designedFromExistingFurniture = false;
            if (Registry.Blocks[num] is FurnitureBlock) {
                int designIndex = FurnitureBlock.GetDesignIndex(Terrain.ExtractData(startValue));
                furnitureDesign = GetDesign(designIndex);
                if (furnitureDesign == null) {
                    componentMiner.ComponentPlayer?.ComponentGui.DisplaySmallMessage(LanguageControl.Get(fName, 0), Color.White, true, false);
                    return;
                }
                design = furnitureDesign.Clone();
                design.LinkedDesign = null;
                design.InteractionMode = FurnitureInteractionMode.None;
                designedFromExistingFurniture = true;
                valuesDictionary.Add(start.Point, startValue);
            }
            else {
                bool shouldConfirm = ShouldConfirmHammerScan(componentMiner, start, startValue, now, confirmed, out bool terrainReady);
                if (!terrainReady || shouldConfirm) {
                    componentMiner.ComponentPlayer?.ComponentGui.DisplaySmallMessage(
                        LanguageControl.Get(fName, terrainReady ? 7 : TerrainLoadingMessage), Color.White, true, false);
                    return;
                }
                if (!TryCollectFurnitureBlocks(start.Point, valuesDictionary, out Point3 point, out Point3 point2, out string error)) {
                    componentMiner.ComponentPlayer?.ComponentGui.DisplaySmallMessage(error, Color.White, true, false);
                    return;
                }
                design = new FurnitureDesign(SubsystemTerrain);
                Point3 point3 = point2 - point;
                int num2 = MathUtils.Max(MathUtils.Max(point3.X, point3.Y, point3.Z) + 1, 2);
                long[] array = new long[num2 * num2 * num2];
                foreach (KeyValuePair<Point3, long> item in valuesDictionary) {
                    Point3 point4 = item.Key - point;
                    array[point4.X + point4.Y * num2 + point4.Z * num2 * num2] = item.Value;
                }
                design.SetValues(num2, array);
                int steps = start.Face > 3 ? CellFace.Vector3ToFace(direction, 3) : CellFace.OppositeFace(start.Face);
                design.Rotate(1, steps);
                Point3 location = design.Box.Location;
                Point3 point5 = new Point3(design.Resolution) - (design.Box.Location + design.Box.Size);
                Point3 delta = new((point5.X - location.X) / 2, -location.Y, (point5.Z - location.Z) / 2);
                design.Shift(delta);
            }
            BuildFurnitureDialog dialog = new(
                design,
                furnitureDesign,
                delegate (bool result) {
                    if (!result || !CanCraftFurnitureWithHammer) {
                        return;
                    }
                    if (NetworkManager.IsClientRunning) {
                        ModsManager.HookAction(
                            "OnNetworkFurnitureHammerRequest",
                            modLoader => {
                                modLoader.OnNetworkFurnitureHammerRequest(design, start);
                                return false;
                            }
                        );
                        return;
                    }
                    FurnitureDesign registeredDesign = TryAddDesign(design);
                    if (registeredDesign == null) {
                        componentMiner.ComponentPlayer?.ComponentGui.DisplaySmallMessage(LanguageControl.Get(fName, 3), Color.White, true, false);
                        return;
                    }
                    CommitFurnitureHammer(
                        componentMiner,
                        registeredDesign,
                        valuesDictionary,
                        start,
                        startValue,
                        designedFromExistingFurniture
                    );
                }
            );
            if (componentMiner.ComponentPlayer != null) {
                DialogsManager.ShowDialog(componentMiner.ComponentPlayer.GuiWidget, dialog);
            }
        }

        public void SwitchToNextState(int x, int y, int z, bool playSound) {
            HashSet<Point3> hashSet = [];
            List<Point3> list = [new(x, y, z)];
            int num = 0;
            while (num < list.Count
                && num < 4096) {
                Point3 item = list[num++];
                if (!hashSet.Add(item)) {
                    continue;
                }
                long cellValue = SubsystemTerrain.Terrain.GetCellValue(item.X, item.Y, item.Z);
                if (Terrain.ExtractContents(cellValue) != Registry.BuiltIn.Furniture) {
                    continue;
                }
                int data = Terrain.ExtractData(cellValue);
                int designIndex = FurnitureBlock.GetDesignIndex(data);
                FurnitureDesign design = GetDesign(designIndex);
                if (design != null
                    && design.LinkedDesign != null
                    && design.LinkedDesign.Index >= 0
                    && (list.Count == 1 || design.InteractionMode == FurnitureInteractionMode.ConnectedMultistate)) {
                    int data2 = FurnitureBlock.SetDesignIndex(
                        data,
                        design.LinkedDesign.Index,
                        design.LinkedDesign.ShadowStrengthFactor,
                        design.LinkedDesign.IsLightEmitter
                    );
                    long value = Terrain.ReplaceData(cellValue, data2);
                    SubsystemTerrain.ChangeCell(item.X, item.Y, item.Z, value);
                    if (design.InteractionMode == FurnitureInteractionMode.ConnectedMultistate) {
                        list.Add(new Point3(item.X - 1, item.Y, item.Z));
                        list.Add(new Point3(item.X + 1, item.Y, item.Z));
                        list.Add(new Point3(item.X, item.Y - 1, item.Z));
                        list.Add(new Point3(item.X, item.Y + 1, item.Z));
                        list.Add(new Point3(item.X, item.Y, item.Z - 1));
                        list.Add(new Point3(item.X, item.Y, item.Z + 1));
                    }
                }
            }
            if (playSound) {
                m_subsystemAudio.PlaySound("Audio/BlockPlaced", 1f, 0f, new Vector3(x, y, z), 2f, true);
            }
        }

        public void GarbageCollectDesigns() {
            GarbageCollectDesigns(m_subsystemItemsScanner.ScanItems());
        }

        public FurnitureSet NewFurnitureSet(string name, string importedFrom) {
            if (name.Length > MaxFurnitureSetNameLength) {
                name = name.Substring(0, MaxFurnitureSetNameLength);
            }
            int num = 0;
            while (FurnitureSets.FirstOrDefault(fs => fs.Name == name) != null) {
                num++;
                name = num > 0 ? name + num.ToString(CultureInfo.InvariantCulture) : name;
            }
            FurnitureSet furnitureSet = new() { Name = name, ImportedFrom = importedFrom };
            m_furnitureSets.Add(furnitureSet);
            return furnitureSet;
        }

        public void DeleteFurnitureSet(FurnitureSet furnitureSet) {
            foreach (FurnitureDesign furnitureSetDesign in GetFurnitureSetDesigns(furnitureSet)) {
                furnitureSetDesign.FurnitureSet = null;
            }
            m_furnitureSets.Remove(furnitureSet);
        }

        public void MoveFurnitureSet(FurnitureSet furnitureSet, int move) {
            int num = m_furnitureSets.IndexOf(furnitureSet);
            if (num >= 0) {
                m_furnitureSets.RemoveAt(num);
                m_furnitureSets.Insert(Math.Clamp(num + move, 0, m_furnitureSets.Count), furnitureSet);
            }
        }

        public void AddToFurnitureSet(FurnitureDesign design, FurnitureSet furnitureSet) {
            foreach (FurnitureDesign item in design.ListChain()) {
                item.FurnitureSet = furnitureSet;
            }
        }

        public const int MaxNetworkFurnitureDesignDataLength = 256 * 1024;

        public const int MaxNetworkFurnitureResolution = 64;

        public static bool TryDeserializeNetworkDesign(
            byte[] data,
            SubsystemTerrain subsystemTerrain,
            out FurnitureDesign design,
            out string error
        ) {
            BlockRegistrySnapshot registry = subsystemTerrain.RuntimeServices.BlockRegistry;
            design = null;
            error = null;
            if (data == null || data.Length == 0 || data.Length > MaxNetworkFurnitureDesignDataLength) {
                error = "家具设计数据无效";
                return false;
            }
            try {
                ValuesDictionary source = new();
                source.ApplyOverridesUseMessagePack(data);
                int resolution = source.GetValue<int>("Resolution");
                if (resolution < FurnitureDesign.MinResolution || resolution > MaxNetworkFurnitureResolution) {
                    error = "家具设计分辨率超出网络限制";
                    return false;
                }
                string name = source.GetValue("Name", string.Empty);
                if (!string.IsNullOrEmpty(name)
                    && (name.Length > 20 || name[0] == ' ' || name[^1] == ' ')) {
                    error = "家具设计名称无效";
                    return false;
                }
                FurnitureInteractionMode interactionMode = source.GetValue<FurnitureInteractionMode>("InteractionMode");
                if (!Enum.IsDefined(typeof(FurnitureInteractionMode), interactionMode)) {
                    error = "家具交互模式无效";
                    return false;
                }
                string values = source.GetValue<string>("Values");
                if (string.IsNullOrEmpty(values)) {
                    error = "家具设计为空";
                    return false;
                }
                int expectedCount = checked(resolution * resolution * resolution);
                int valueCount = 0;
                bool hasSolidValue = false;
                foreach (string run in values.Split([','], StringSplitOptions.RemoveEmptyEntries)) {
                    string[] parts = run.Split(['*'], StringSplitOptions.None);
                    if (parts.Length != 2
                        || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int runLength)
                        || !long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long value)
                        || (value & ~(Terrain.ContentsMask | Terrain.LightMask | Terrain.DataMask)) != 0
                        || runLength <= 0) {
                        error = "家具设计数据格式无效";
                        return false;
                    }
                    valueCount = checked(valueCount + runLength);
                    if (valueCount > expectedCount) {
                        error = "家具设计数据过大";
                        return false;
                    }
                    if (value != 0) {
                        int contents = Terrain.ExtractContents(value);
                        if (contents < 0
                            || contents >= registry.Blocks.Length
                            || registry.Blocks[contents] == null
                            || !IsValueAllowed(registry, value)) {
                            error = "家具设计包含不可用方块";
                            return false;
                        }
                        hasSolidValue = true;
                    }
                }
                if (valueCount != expectedCount || !hasSolidValue) {
                    error = "家具设计数据不完整";
                    return false;
                }
                ValuesDictionary sanitized = new();
                if (!string.IsNullOrEmpty(name)) {
                    sanitized.SetValue("Name", name);
                }
                sanitized.SetValue("TerrainUseCount", 0);
                sanitized.SetValue("Resolution", resolution);
                sanitized.SetValue("InteractionMode", interactionMode);
                sanitized.SetValue("Values", values);
                design = new FurnitureDesign(-1, subsystemTerrain, sanitized);
                return true;
            }
            catch (Exception ex) {
                error = "家具设计数据无效";
                Log.Warning($"Rejected network furniture design: {ex.Message}");
                return false;
            }
        }
        public bool TryPrepareNetworkFurnitureHammer(
            ComponentPlayer player,
            FurnitureDesign requestedDesign,
            CellFace start,
            out FurnitureDesign design,
            out Dictionary<Point3, long> valuesDictionary,
            out long startValue,
            out string error
        ) {
            design = null;
            valuesDictionary = new();
            startValue = 0;
            error = null;
            if (!CanCraftFurnitureWithHammer) {
                error = LanguageControl.Get(fName, 9);
                return false;
            }
            if (player?.ComponentMiner == null || requestedDesign == null) {
                error = "家具锤请求无效";
                return false;
            }
            if (start.Face < 0 || start.Face > 5 || !SubsystemTerrain.Terrain.IsCellValid(start.X, start.Y, start.Z)) {
                error = "家具锤目标无效";
                return false;
            }
            long activeBlockValue = player.ComponentMiner.ActiveBlockValue;
            int activeContents = Terrain.ExtractContents(activeBlockValue);
            if (activeContents < 0
                || activeContents >= Registry.Blocks.Length
                || Registry.Blocks[activeContents] is not HammerBlock activeHammer) {
                error = "玩家当前未装备家具锤";
                return false;
            }
            int durabilityRemains = activeHammer.GetDurability(activeBlockValue)
                - activeHammer.GetDamage(activeBlockValue)
                + 1;
            if (durabilityRemains < 1) {
                error = LanguageControl.Get(fName, 5);
                return false;
            }
            float reach = m_subsystemGameInfo.WorldSettings.Rules.GameMode == GameMode.Creative
                ? player.ComponentMiner.RuntimeServices.SimulationSettings.CreativeReach
                : 5f;
            reach = Math.Min(reach, player.ComponentMiner.RuntimeServices.SimulationSettings.VisibilityRange);
            Vector3 eyePosition = player.ComponentCreatureModel.EyePosition;
            Vector3 targetPosition = new Vector3(start.Point) + new Vector3(0.5f);
            if (Vector3.DistanceSquared(eyePosition, targetPosition) > (reach + 1f) * (reach + 1f)) {
                error = "家具锤目标超出范围";
                return false;
            }

            if (!SubsystemTerrain.TerrainUpdater.TryGetResidentCell(start.Point, out startValue)) {
                error = LanguageControl.Get(fName, TerrainLoadingMessage);
                return false;
            }
            int contents = Terrain.ExtractContents(startValue);
            if (contents == Registry.BuiltIn.Furniture) {
                int designIndex = FurnitureBlock.GetDesignIndex(Terrain.ExtractData(startValue));
                FurnitureDesign existingDesign = GetDesign(designIndex);
                if (existingDesign == null) {
                    error = "家具设计不存在";
                    return false;
                }
                // The client may have renamed, rotated, resized, or otherwise edited
                // the cloned furniture design in the dialog. The target and source
                // cells are authoritative on the server; the validated design remains
                // the client's requested result.
                design = requestedDesign;
                valuesDictionary[start.Point] = startValue;
            }
            else {
                if (!TryCollectFurnitureBlocks(start.Point, valuesDictionary, out _, out _, out error)) {
                    return false;
                }
                design = requestedDesign;
            }
            FurnitureDesign registeredDesign = TryAddDesign(design);
            if (registeredDesign == null) {
                error = LanguageControl.Get(fName, 3);
                return false;
            }
            design = registeredDesign;
            return true;
        }

        private bool ShouldConfirmHammerScan(ComponentMiner miner, CellFace target, long value, double now, bool confirmed, out bool terrainReady) {
            terrainReady = true;
            if (confirmed || !IsLikelyGround(target, out terrainReady)) {
                return false;
            }
            m_hammerConfirmations.Add(miner, new HammerConfirmation(target, Terrain.ReplaceLight(value, 0), now));
            return true;
        }

        private bool ConsumeHammerConfirmation(ComponentMiner miner, CellFace target, long value, double now) {
            if (!m_hammerConfirmations.TryGetValue(miner, out HammerConfirmation pending)) {
                return false;
            }
            m_hammerConfirmations.Remove(miner);
            return pending.Target.Equals(target)
                && pending.Value == Terrain.ReplaceLight(value, 0)
                && now >= pending.Time
                && now - pending.Time <= HammerConfirmationSeconds;
        }

        private bool IsLikelyGround(CellFace start, out bool terrainReady) {
            terrainReady = true;
            if (start.Face != 4) {
                return false;
            }
            Terrain terrain = SubsystemTerrain.Terrain;
            TerrainUpdater updater = SubsystemTerrain.TerrainUpdater;
            Queue<Point3> pending = new();
            HashSet<Point3> visited = [start.Point];
            pending.Enqueue(start.Point);
            int occupied = 0;
            int supported = 0;
            int edges = 0;
            // 只检查目标周围 9×9 范围内与目标相连的表层。
            while (pending.TryDequeue(out Point3 point)) {
                if (!updater.TryGetResidentCell(point, out long value)) {
                    terrainReady = false;
                    return false;
                }
                Block block = Registry.Blocks[Terrain.ExtractContents(value)];
                if (block == null || !block.IsCollidable_(value) || IsValueDisallowed(Registry, value) || !block.CanBlockBeBuiltIntoFurniture(value)) {
                    continue;
                }
                occupied++;
                Point3 support = point - Point3.UnitY;
                if (terrain.IsCellValid(support)) {
                    if (!updater.TryGetResidentCell(support, out long below)) {
                        terrainReady = false;
                        return false;
                    }
                    if (Registry.Blocks[Terrain.ExtractContents(below)]?.IsCollidable_(below) == true) {
                        supported++;
                    }
                }
                if (point.X == start.X - GroundProbeRadius) edges |= 1;
                if (point.X == start.X + GroundProbeRadius) edges |= 2;
                if (point.Z == start.Z - GroundProbeRadius) edges |= 4;
                if (point.Z == start.Z + GroundProbeRadius) edges |= 8;
                for (int face = 0; face < 4; face++) {
                    Point3 neighbor = point + CellFace.FaceToPoint3(face);
                    if (Math.Abs(neighbor.X - start.X) <= GroundProbeRadius
                        && Math.Abs(neighbor.Z - start.Z) <= GroundProbeRadius
                        && terrain.IsCellValid(neighbor.X, neighbor.Y, neighbor.Z)
                        && visited.Add(neighbor)) {
                        pending.Enqueue(neighbor);
                    }
                }
            }
            return occupied >= 25 && supported * 3 >= occupied * 2
                && System.Numerics.BitOperations.PopCount((uint)edges) >= 3;
        }

        private bool TryCollectFurnitureBlocks(
            Point3 start,
            Dictionary<Point3, long> valuesDictionary,
            out Point3 min,
            out Point3 max,
            out string error
        ) {
            error = null;
            min = max = start;
            Terrain terrain = SubsystemTerrain.Terrain;
            TerrainUpdater updater = SubsystemTerrain.TerrainUpdater;
            bool requireTerrainEdits = !NetworkManager.IsClientRunning
                && m_subsystemGameInfo.WorldSettings.TerrainRules.TerrainGenerationMode is not (TerrainGenerationMode.FlatContinent or TerrainGenerationMode.FlatIsland);
            Stack<Point3> pending = new();
            HashSet<Point3> scannedPoints = [start];
            pending.Push(start);
            while (pending.TryPop(out Point3 point)) {
                if (!terrain.IsCellValid(point.X, point.Y, point.Z)) {
                    continue;
                }
                if (!updater.TryGetResidentCell(point, out long value)) {
                    error = LanguageControl.Get(fName, TerrainLoadingMessage);
                    return false;
                }
                if (IsValueDisallowed(Registry, value)) {
                    error = LanguageControl.Get(fName, 1);
                    return false;
                }
                bool allowed;
                try {
                    allowed = IsValueAllowed(Registry, value);
                }
                catch {
                    error = LanguageControl.Get(fName, 1);
                    return false;
                }
                if (!allowed) {
                    continue;
                }
                if (requireTerrainEdits && terrain.GetColumnAtCell(point.X, point.Z)?.HasTerrainEdits != true) {
                    error = LanguageControl.Get(fName, 4);
                    return false;
                }
                min.X = Math.Min(min.X, point.X);
                min.Y = Math.Min(min.Y, point.Y);
                min.Z = Math.Min(min.Z, point.Z);
                max.X = Math.Max(max.X, point.X);
                max.Y = Math.Max(max.Y, point.Y);
                max.Z = Math.Max(max.Z, point.Z);
                if (valuesDictionary.Count >= MaxHammerScanBlocks) {
                    error = LanguageControl.Get(fName, 8);
                    return false;
                }
                // The existing furniture format stores every voxel of a cubic grid.
                if (max.X - min.X >= FurnitureDesign.MaxResolution
                    || max.Y - min.Y >= FurnitureDesign.MaxResolution
                    || max.Z - min.Z >= FurnitureDesign.MaxResolution) {
                    error = LanguageControl.Get(fName, 2);
                    return false;
                }
                valuesDictionary.Add(point, value);
                for (int face = 0; face < 6; face++) {
                    Point3 neighbor = point + CellFace.FaceToPoint3(face);
                    if (scannedPoints.Add(neighbor)) {
                        pending.Push(neighbor);
                    }
                }
            }
            if (valuesDictionary.Count == 0) {
                error = LanguageControl.Get(fName, "6");
                return false;
            }
            return true;
        }

        public bool CommitFurnitureHammer(
            ComponentMiner componentMiner,
            FurnitureDesign design,
            Dictionary<Point3, long> valuesDictionary,
            CellFace start,
            long startValue,
            bool designedFromExistingFurniture
        ) {
            if (!CanCraftFurnitureWithHammer) {
                return false;
            }
            bool destroyDesignBlocks = false;
            long value = Terrain.MakeBlockValue(
                Registry.BuiltIn.Furniture,
                0,
                FurnitureBlock.SetDesignIndex(0, design.Index, design.ShadowStrengthFactor, design.IsLightEmitter)
            );
            int count = Math.Clamp(design.Resolution, 4, 8);
            int toolDamageCount = 1;
            ModsManager.HookAction(
                "OnFurnitureDesigned",
                modLoader => {
                    modLoader.OnFurnitureDesigned(
                        design,
                        designedFromExistingFurniture,
                        ref count,
                        ref destroyDesignBlocks,
                        ref toolDamageCount
                    );
                    return false;
                }
            );
            toolDamageCount = Math.Max(toolDamageCount, 0);
            long activeBlockValue = componentMiner.ActiveBlockValue;
            int activeContents = Terrain.ExtractContents(activeBlockValue);
            Block block = activeContents >= 0 && activeContents < Registry.Blocks.Length
                ? Registry.Blocks[activeContents]
                : null;
            int durabilityRemains = block == null
                ? 0
                : block.GetDurability(activeBlockValue) - block.GetDamage(activeBlockValue) + 1;
            if (durabilityRemains < toolDamageCount) {
                componentMiner.ComponentPlayer?.ComponentGui.DisplaySmallMessage(
                    LanguageControl.Get(fName, 5),
                    Color.White,
                    true,
                    false
                );
                return false;
            }
            componentMiner.DamageActiveTool(toolDamageCount);
            if (destroyDesignBlocks) {
                foreach (KeyValuePair<Point3, long> item in valuesDictionary) {
                    SubsystemTerrain.DestroyCell(0, item.Key.X, item.Key.Y, item.Key.Z, 0, true, true);
                }
            }
            m_subsystemPickables.AddPickable(
                value,
                count,
                componentMiner.ComponentCreature.ComponentBody.Matrix.Translation
                    + componentMiner.ComponentCreature.ComponentBody.Matrix.Forward
                    + Vector3.UnitY,
                null,
                null
            );
            componentMiner.Poke(false);
            for (int i = 0; i < 3; i++) {
                Time.QueueTimeDelayedExecution(
                    Time.FrameStartTime + i * 0.25f,
                    () => m_subsystemSoundMaterials.PlayImpactSound(startValue, new Vector3(start.Point), 1f),
                    owner: Project
                );
            }
            if (componentMiner.ComponentCreature.PlayerStats != null) {
                componentMiner.ComponentCreature.PlayerStats.FurnitureItemsMade += count;
            }
            CreateDesign(componentMiner, design, valuesDictionary, start, startValue, false);
            return true;
        }
        public FurnitureDesign CreateDesign(ComponentMiner componentMiner, FurnitureDesign design, Dictionary<Point3, long> valuesDictionary, CellFace start, long startValue, bool tryAdd = true) {
            if (tryAdd) {
                FurnitureDesign existingDesign = TryAddDesignChain(design, true);
                if (existingDesign == design) {
                    foreach (FurnitureDesign item in design.ListChain()) {
                        m_furnitureDesigns[item.Index] = item;
                    }
                }
                else if (existingDesign != null) {
                    design = existingDesign;
                }
                else {
                    componentMiner.ComponentPlayer?.ComponentGui.DisplaySmallMessage("无法创建家具设计：存储空间不足", Color.White, true, false);
                    return null;
                }
            }

            // 应用设计到地形
            foreach (KeyValuePair<Point3, long> pair in valuesDictionary) {
                long value = pair.Value;
                int contents = Terrain.ExtractContents(value);
                if (contents == Registry.BuiltIn.Furniture) // FurnitureBlock
                {
                    long newData = Terrain.ReplaceData(value, FurnitureBlock.SetDesignIndex(Terrain.ExtractData(value), design.Index, 0, true));
                    SubsystemTerrain.ChangeCell(pair.Key.X, pair.Key.Y, pair.Key.Z, newData);
                }
            }

            return design;
        }

        public IEnumerable<FurnitureDesign> GetFurnitureSetDesigns(FurnitureSet furnitureSet) {
            return m_furnitureDesigns.Where(fd => fd != null && fd.FurnitureSet == furnitureSet);
        }

        public static List<FurnitureDesign> LoadFurnitureDesigns(SubsystemTerrain subsystemTerrain, ValuesDictionary valuesDictionary) =>
            LoadFurnitureDesigns(subsystemTerrain, valuesDictionary, null);

        internal static List<FurnitureDesign> LoadFurnitureDesigns(SubsystemTerrain subsystemTerrain, ValuesDictionary valuesDictionary,
            Func<long, long> remapValue) {
            List<FurnitureDesign> list = [];
            foreach (KeyValuePair<string, object> item2 in valuesDictionary) {
                int index = int.Parse(item2.Key, CultureInfo.InvariantCulture);
                ValuesDictionary valuesDictionary2 = (ValuesDictionary)item2.Value;
                FurnitureDesign item = new(index, subsystemTerrain, valuesDictionary2, remapValue);
                list.Add(item);
            }
            foreach (FurnitureDesign design in list) {
                if (design.m_loadTimeLinkedDesignIndex >= 0) {
                    design.LinkedDesign = list.FirstOrDefault(d => d.Index == design.m_loadTimeLinkedDesignIndex);
                }
            }
            return list;
        }

        public static void SaveFurnitureDesigns(ValuesDictionary valuesDictionary, ICollection<FurnitureDesign> designs) =>
            SaveFurnitureDesigns(valuesDictionary, designs, null);

        internal static void SaveFurnitureDesigns(ValuesDictionary valuesDictionary, ICollection<FurnitureDesign> designs, Func<long, long> remapValue) {
            foreach (FurnitureDesign design in designs) {
                valuesDictionary.SetValue(design.Index.ToString(CultureInfo.InvariantCulture), design.Save(remapValue));
            }
        }

        public override void OnBlockAdded(long value, long oldValue, int x, int y, int z) {
            AddTerrainFurniture(value);
            AddParticleSystems(value, x, y, z);
        }

        public override void OnBlockRemoved(long value, long newValue, int x, int y, int z) {
            RemoveTerrainFurniture(value);
            RemoveParticleSystems(x, y, z);
        }

        public override void OnBlockModified(long value, long oldValue, int x, int y, int z) {
            RemoveTerrainFurniture(oldValue);
            RemoveParticleSystems(x, y, z);
            AddTerrainFurniture(value);
            AddParticleSystems(value, x, y, z);
        }

        public override void OnBlockGenerated(long value, int x, int y, int z, bool isLoaded) {
            if (!isLoaded) {
                AddTerrainFurniture(value);
            }
            AddParticleSystems(value, x, y, z);
        }

        public override void OnChunkDiscarding(TerrainColumn chunk) {
            List<Point3> list = [];
            foreach (Point3 key in m_particleSystemsByCell.Keys) {
                if (key.X >= chunk.Origin.X
                    && key.X < chunk.Origin.X + 16
                    && key.Z >= chunk.Origin.Y
                    && key.Z < chunk.Origin.Y + 16) {
                    list.Add(key);
                }
            }
            foreach (Point3 item in list) {
                RemoveParticleSystems(item.X, item.Y, item.Z);
            }
        }

        public override bool OnInteract(TerrainRaycastResult raycastResult, ComponentMiner componentMiner) {
            long cellValue = SubsystemTerrain.Terrain.GetCellValue(raycastResult.CellFace.X, raycastResult.CellFace.Y, raycastResult.CellFace.Z);
            if (Terrain.ExtractContents(cellValue) == Registry.BuiltIn.Furniture) {
                int designIndex = FurnitureBlock.GetDesignIndex(Terrain.ExtractData(cellValue));
                FurnitureDesign design = GetDesign(designIndex);
                if (design != null
                    && (design.InteractionMode == FurnitureInteractionMode.Multistate
                        || design.InteractionMode == FurnitureInteractionMode.ConnectedMultistate)) {
                    SwitchToNextState(raycastResult.CellFace.X, raycastResult.CellFace.Y, raycastResult.CellFace.Z, true);
                    return true;
                }
            }
            return false;
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
            m_subsystemSoundMaterials = Project.FindSubsystem<SubsystemSoundMaterials>(true);
            m_subsystemItemsScanner = Project.FindSubsystem<SubsystemItemsScanner>(true);
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemPickables = Project.FindSubsystem<SubsystemPickables>(true);
            m_subsystemParticles = Project.FindSubsystem<SubsystemParticles>(true);
            ValuesDictionary value = valuesDictionary.GetValue<ValuesDictionary>("FurnitureDesigns");
            foreach (FurnitureDesign item in LoadFurnitureDesigns(SubsystemTerrain, value)) {
                m_furnitureDesigns[item.Index] = item;
            }
            foreach (ValuesDictionary item2 in valuesDictionary.GetValue<ValuesDictionary>("FurnitureSets")
                .Values.Where(v => v is ValuesDictionary)) {
                string value2 = item2.GetValue<string>("Name");
                string value3 = item2.GetValue<string>("ImportedFrom", null);
                string value4 = item2.GetValue<string>("Indices");
                int[] array = HumanReadableConverter.ValuesListFromString<int>(';', value4);
                FurnitureSet furnitureSet = new() { Name = value2, ImportedFrom = value3 };
                m_furnitureSets.Add(furnitureSet);
                int[] array2 = array;
                foreach (int num in array2) {
                    if (num >= 0
                        && num < m_furnitureDesigns.Length
                        && m_furnitureDesigns[num] != null) {
                        m_furnitureDesigns[num].FurnitureSet = furnitureSet;
                    }
                }
            }
            m_subsystemItemsScanner.ItemsScanned += GarbageCollectDesigns;
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            base.Save(valuesDictionary);
            GarbageCollectDesigns();
            ValuesDictionary valuesDictionary2 = new();
            valuesDictionary.SetValue("FurnitureDesigns", valuesDictionary2);
            SaveFurnitureDesigns(valuesDictionary2, m_furnitureDesigns.Where(d => d != null).ToArray());
            ValuesDictionary valuesDictionary3 = new();
            valuesDictionary.SetValue("FurnitureSets", valuesDictionary3);
            int num = 0;
            foreach (FurnitureSet furnitureSet in FurnitureSets) {
                ValuesDictionary valuesDictionary4 = new();
                valuesDictionary3.SetValue(num.ToString(CultureInfo.InvariantCulture), valuesDictionary4);
                valuesDictionary4.SetValue("Name", furnitureSet.Name);
                if (furnitureSet.ImportedFrom != null) {
                    valuesDictionary4.SetValue("ImportedFrom", furnitureSet.ImportedFrom);
                }
                string value = HumanReadableConverter.ValuesListToString(
                    ';',
                    (from d in GetFurnitureSetDesigns(furnitureSet) select d.Index).ToArray()
                );
                valuesDictionary4.SetValue("Indices", value);
                num++;
            }
        }

        public void AddDesign(int index, FurnitureDesign design) {
            m_furnitureDesigns[index] = design;
            design.Index = index;
            design.m_terrainUseCount = 0;
        }

        public void AddTerrainFurniture(long value) {
            if (Terrain.ExtractContents(value) == Registry.BuiltIn.Furniture) {
                int designIndex = FurnitureBlock.GetDesignIndex(Terrain.ExtractData(value));
                if (designIndex < m_furnitureDesigns.Length) {
                    m_furnitureDesigns[designIndex].m_terrainUseCount++;
                }
            }
        }

        public void RemoveTerrainFurniture(long value) {
            if (Terrain.ExtractContents(value) == Registry.BuiltIn.Furniture) {
                int designIndex = FurnitureBlock.GetDesignIndex(Terrain.ExtractData(value));
                if (designIndex < m_furnitureDesigns.Length) {
                    m_furnitureDesigns[designIndex].m_terrainUseCount = MathUtils.Max(m_furnitureDesigns[designIndex].m_terrainUseCount - 1, 0);
                }
            }
        }

        public void GarbageCollectDesigns(ReadOnlyList<ScannedItemData> allExistingItems) {
            if (NetworkManager.IsClientRunning) return;
            for (int i = 0; i < m_furnitureDesigns.Length; i++) {
                if (m_furnitureDesigns[i] != null) {
                    m_furnitureDesigns[i].m_gcUsed = m_furnitureDesigns[i].m_terrainUseCount > 0;
                }
            }
            foreach (ScannedItemData item in allExistingItems) {
                if (Terrain.ExtractContents(item.Value) == Registry.BuiltIn.Furniture) {
                    int designIndex = FurnitureBlock.GetDesignIndex(Terrain.ExtractData(item.Value));
                    FurnitureDesign design = GetDesign(designIndex);
                    if (design != null) {
                        design.m_gcUsed = true;
                    }
                }
            }
            for (int j = 0; j < m_furnitureDesigns.Length; j++) {
                if (m_furnitureDesigns[j] != null
                    && m_furnitureDesigns[j].m_gcUsed) {
                    FurnitureDesign linkedDesign = m_furnitureDesigns[j].LinkedDesign;
                    while (linkedDesign != null
                        && !linkedDesign.m_gcUsed) {
                        linkedDesign.m_gcUsed = true;
                        linkedDesign = linkedDesign.LinkedDesign;
                    }
                }
            }
            for (int k = 0; k < m_furnitureDesigns.Length; k++) {
                if (m_furnitureDesigns[k] != null
                    && !m_furnitureDesigns[k].m_gcUsed
                    && m_furnitureDesigns[k].FurnitureSet == null) {
                    FurnitureDesign design = m_furnitureDesigns[k];
                    design.Index = -1;
                    m_furnitureDesigns[k] = null;
                }
            }
        }

        public static bool IsValueAllowed(BlockRegistrySnapshot registry, long value) {
            int contents = Terrain.ExtractContents(value);
            Block block = registry.Blocks[contents];
            return block.CanBlockBeBuiltIntoFurniture(value);
        }

        public static bool IsValueDisallowed(BlockRegistrySnapshot registry, long value) {
            int num = Terrain.ExtractContents(value);
            int data = Terrain.ExtractData(value);
            if ((num == registry.BuiltIn.Water || num == registry.BuiltIn.Magma)
                && FluidBlock.GetLevel(data) != 0
                && FluidBlock.GetIsTop(data)) {
                return true;
            }
            return false;
        }

        public void AddParticleSystems(long value, int x, int y, int z) {
            if (Terrain.ExtractContents(value) != Registry.BuiltIn.Furniture) {
                return;
            }
            int data = Terrain.ExtractData(value);
            int rotation = FurnitureBlock.GetRotation(data);
            int designIndex = FurnitureBlock.GetDesignIndex(data);
            FurnitureDesign design = GetDesign(designIndex);
            if (design == null) {
                return;
            }
            List<FireParticleSystem> list = [];
            BoundingBox[] torchPoints = design.GetTorchPoints(rotation);
            if (torchPoints.Length != 0) {
                BoundingBox[] array = torchPoints;
                for (int i = 0; i < array.Length; i++) {
                    BoundingBox boundingBox = array[i];
                    float num = (boundingBox.Size().X + boundingBox.Size().Y + boundingBox.Size().Z) / 3f;
                    float size = Math.Clamp(1.5f * num, 0.1f, 1f);
                    FireParticleSystem fireParticleSystem = new(new Vector3(x, y, z) + boundingBox.Center(), size, 32f);
                    m_subsystemParticles.AddParticleSystem(fireParticleSystem);
                    list.Add(fireParticleSystem);
                }
            }
            if (list.Count > 0) {
                m_particleSystemsByCell[new Point3(x, y, z)] = list;
            }
        }

        public void RemoveParticleSystems(int x, int y, int z) {
            if (m_particleSystemsByCell.TryGetValue(new Point3(x, y, z), out List<FireParticleSystem> value)) {
                foreach (FireParticleSystem item in value) {
                    item.IsStopped = true;
                }
                m_particleSystemsByCell.Remove(new Point3(x, y, z));
            }
        }
    }
}


