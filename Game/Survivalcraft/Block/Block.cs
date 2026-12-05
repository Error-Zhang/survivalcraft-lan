using Engine;
using Engine.Graphics;

namespace Game {
    public abstract class Block {
        public int BlockIndex { get; internal set; }

        public virtual string ResourceId => RegisteredResourceId;

        internal string RegisteredResourceId { get; set; }

        public BlockProperties Properties { get; internal set; } = BlockProperties.Default;

        [Obsolete("overrode \"IsIndexDynamic\" instead.")]
        public bool StaticBlockIndex = false;
#pragma warning disable CS0618
        public virtual bool IsIndexDynamic => !StaticBlockIndex;
#pragma warning restore CS0618
        public virtual Vector3 GetFirstPersonOffset(int value) => Properties.Appearance.FirstPersonOffset;

        public virtual Vector3 GetFirstPersonRotation(int value) => Properties.Appearance.FirstPersonRotation;
        public virtual float GetInHandScale(int value) => Properties.Appearance.InHandScale;
        public virtual Vector3 GetInHandOffset(int value) => Properties.Appearance.InHandOffset;
        public virtual Vector3 GetInHandRotation(int value) => Properties.Appearance.InHandRotation;
        BlockDropTable m_dropTable;

        protected bool HasConfiguredDrops => m_dropTable != null;

        internal void SetDropTable(BlockDropTable table) => m_dropTable = table;

        internal virtual double GetExpectedDropExperience(int value) => m_dropTable?.ExpectedExperience ?? 0d;

        public int DefaultTextureSlot;

        public int TopTextureSlot = -1;

        public int SideTextureSlot = -1;

        public int BottomTextureSlot = -1;

        Dictionary<(BlockTextureKind Kind, string Role, string Variant), int> m_textureBindings;

        internal void SetTextureBinding(BlockTextureBinding binding) {
            int slot = BlockTextureAtlas.GetSlot(binding.Id);
            if (binding.Variant.Length == 0) {
                switch (binding.Kind, binding.Role) {
                    case (BlockTextureKind.Texture, _): DefaultTextureSlot = slot; return;
                    case (BlockTextureKind.Face, "Top"): TopTextureSlot = slot; return;
                    case (BlockTextureKind.Face, "Side"): SideTextureSlot = slot; return;
                    case (BlockTextureKind.Face, "Bottom"): BottomTextureSlot = slot; return;
                }
            }
            (m_textureBindings ??= []).Add((binding.Kind, binding.Role, binding.Variant), slot);
        }

        protected int GetVariantTextureSlot(string variant, int fallback = -1) =>
            GetTextureBinding(BlockTextureKind.Texture, "", variant, fallback < 0 ? DefaultTextureSlot : fallback);

        protected int GetNamedFaceTextureSlot(string face, int fallback = -1, string variant = "") {
            int defaultSlot = face switch {
                "Top" => TopTextureSlot,
                "Side" => SideTextureSlot,
                "Bottom" => BottomTextureSlot,
                _ => -1
            };
            return GetTextureBinding(BlockTextureKind.Face, face, variant,
                defaultSlot >= 0 ? defaultSlot : fallback >= 0 ? fallback : DefaultTextureSlot);
        }

        protected int GetPartTextureSlot(string part, int fallback = -1, string variant = "") =>
            GetTextureBinding(BlockTextureKind.Part, part, variant, fallback < 0 ? DefaultTextureSlot : fallback);

        protected bool TryGetPartTextureSlot(string part, out int slot) {
            slot = -1;
            return m_textureBindings?.TryGetValue((BlockTextureKind.Part, part, ""), out slot) == true;
        }

        int GetTextureBinding(BlockTextureKind kind, string role, string variant, int fallback) {
            if (m_textureBindings == null) {
                return fallback;
            }
            if (m_textureBindings.TryGetValue((kind, role, variant), out int slot)) {
                return slot;
            }
            if (variant.Length > 0 && m_textureBindings.TryGetValue((kind, role, ""), out slot)) {
                return slot;
            }
            return fallback;
        }

        public Random Random = new();

        public static BoundingBox[] m_defaultCollisionBoxes = [new(Vector3.Zero, Vector3.One)];
        public virtual float GetDensity(int value) => Properties.Physics.Density;

        public virtual float GetFirstPersonScale(int value) => Properties.Appearance.FirstPersonScale;

        protected virtual (int Shift, int Mask) DamageField => (4, 0xFFF);

        public virtual void Initialize() => ValidateDurability(Properties.Tool.Durability, ResourceId ?? GetType().Name);

        internal void ValidateDurability(int durability, string location) {
            int maximum = DamageField.Mask;
            if (durability < -1 || durability > maximum) {
                throw new InvalidDataException($"{location}: Tool.Durability {durability} must be between -1 and {maximum}.");
            }
        }

        public virtual TerrainVertex SetDiggingCrackingTextureTransform(TerrainVertex vertex) {
            byte b = (byte)((vertex.Color.R + vertex.Color.G + vertex.Color.B) / 3);
            vertex.Tx = (short)(vertex.Tx * 16f);
            vertex.Ty = (short)(vertex.Ty * 16f);
            vertex.Color = new Color(b, b, b, (byte)128);
            return vertex;
        }

        public virtual Texture2D GetDiggingCrackingTexture(ComponentMiner miner, float digProgress, int value, Texture2D[] defaultCrackTextures) {
            int num2 = Math.Clamp((int)(digProgress * 8f), 0, 7);
            return defaultCrackTextures[num2];
        }

        public virtual bool GetIsDiggingTransparent(int value) => Properties.Mining.IsDiggingTransparent;

        public virtual float GetObjectShadowStrength(int value) => Properties.Lighting.ObjectShadowStrength;

        public virtual float GetFuelHeatLevel(int value) => Properties.Fire.FuelHeatLevel;

        public virtual float GetExplosionResilience(int value) => Properties.Explosion.ExplosionResilience;

        public virtual float GetExplosionPressure(int value) => Properties.Explosion.DefaultExplosionPressure;

        public virtual int GetMaxStacking(int value) => Properties.Item.MaxStacking;

        public virtual float GetFuelFireDuration(int value) => Properties.Fire.FuelFireDuration;

        public virtual float GetProjectileResilience(int value) => Properties.Combat.ProjectileResilience;
        public virtual float GetFireDuration(int value) => Properties.Fire.FireDuration;

        public virtual float GetProjectileStickProbability(int value) => Properties.Combat.ProjectileStickProbability;

        public virtual bool MatchCrafingId(string CraftId) => CraftId == Properties.Item.CraftingId;

        public virtual int GetPlayerLevelRequired(int value) => Properties.Tool.PlayerLevelRequired;

        public virtual bool HasCollisionBehavior_(int value) => Properties.Physics.HasCollisionBehavior;

        public virtual string GetDisplayName(SubsystemTerrain subsystemTerrain, int value) {
            int data = Terrain.ExtractData(value);
            if (TryGetLocalizedText(data, "DisplayName", out string result)) {
                return result;
            }
            return Properties.Catalog.DefaultDisplayName;
        }

        /// <summary>
        ///     设置材质(正方形)单行格子(分割后每个材质)数,对放置后的方块无效
        /// </summary>
        /// <param name="value">材质(正方形)单行格子(分割后每个材质)数</param>
        public virtual int GetTextureSlotCount(int value) => 16;

        public virtual bool IsEditable_(int value) => Properties.Interaction.IsEditable;

        public virtual bool IsAimable_(int value) => Properties.Combat.IsAimable;

        public virtual bool Eat(ComponentVitalStats vitalStats, int value) => false;

        public virtual bool CanWear(int value) => false;

        public virtual ClothingData GetClothingData(int value) => null;

        public virtual int GetToolLevel(int value) => Properties.Tool.ToolLevel;

        public virtual bool IsCollidable_(int value) => Properties.Physics.IsCollidable;
        /// <summary>
        /// 用于判断身体组件与某特定方块是否可发生碰撞
        /// </summary>
        /// <param name="componentBody"></param>
        /// <param name="value"></param>
        /// <returns></returns>
        public virtual bool GetIsCollidable(ComponentBody componentBody, int value) => IsCollidable_(value);

        public virtual bool IsTransparent_(int value) => Properties.Appearance.IsTransparent;

        public virtual bool GenerateFacesForSameNeighbors_(int value) => Properties.Appearance.GenerateFacesForSameNeighbors;

        public virtual bool IsFluidBlocker_(int value) => Properties.Physics.IsFluidBlocker;

        public virtual bool IsGatherable_(int value) => Properties.Interaction.IsGatherable;

        public virtual bool IsNonDuplicable_(int value) => Properties.Item.IsNonDuplicable;

        public virtual bool IsPlaceable_(int value) => Properties.Interaction.IsPlaceable;


        public virtual bool IsPlacementTransparent_(int value) => Properties.Interaction.IsPlacementTransparent;

        public virtual bool IsStickable_(int value) => Properties.Combat.IsStickable;

        public virtual float GetProjectileSpeed(int value) => Properties.Combat.ProjectileSpeed;

        public virtual float GetProjectileDamping(int value) => Properties.Combat.ProjectileDamping;

        public virtual string GetDescription(int value) {
            int data = Terrain.ExtractData(value);
            if (TryGetLocalizedText(data, "Description", out string r)) {
                return r;
            }
            return Properties.Catalog.DefaultDescription;
        }

        internal bool TryGetLocalizedText(int data, string property, out string text) {
            if (RegisteredResourceId != null && LanguageControl.TryGetBlock($"{RegisteredResourceId}:{data}", property, out text)) {
                return true;
            }
            return LanguageControl.TryGetBlock($"{GetType().Name}:{data}", property, out text);
        }

        public virtual FoodType GetFoodType(int value) => Properties.Food.FoodType;

        public virtual string GetCategory(int value) => Properties.Catalog.Category;

        public virtual float GetDigResilience(int value) => Properties.Mining.DigResilience;

        public virtual BlockDigMethod GetBlockDigMethod(int value) => Properties.Mining.DigMethod;

        public virtual float GetShovelPower(int value) => Properties.Tool.ShovelPower;

        public virtual float GetQuarryPower(int value) => Properties.Tool.QuarryPower;

        public virtual float GetHackPower(int value) => Properties.Tool.HackPower;

        public virtual IEnumerable<int> GetCreativeValues() {
            if (Properties.Catalog.DefaultCreativeData >= 0) {
                yield return Terrain.ReplaceContents(Terrain.ReplaceData(0, Properties.Catalog.DefaultCreativeData), BlockIndex);
            }
        }

        public virtual bool GetAlignToVelocity(int value) => Properties.Combat.AlignToVelocity;

        public virtual bool IsInteractive(SubsystemTerrain subsystemTerrain, int value) => Properties.Interaction.DefaultIsInteractive;

        public virtual IEnumerable<CraftingRecipe> GetProceduralCraftingRecipes() {
            yield break;
        }

        public virtual CraftingRecipe GetAdHocCraftingRecipe(SubsystemTerrain subsystemTerrain,
            string[] ingredients,
            float heatLevel,
            float playerLevel) => null;

        public virtual bool IsFaceTransparent(SubsystemTerrain subsystemTerrain, int face, int value) => Properties.Appearance.IsTransparent;

        public virtual bool ShouldGenerateFace(SubsystemTerrain subsystemTerrain,
            int face,
            int value,
            int neighborValue,
            int x,
            int y,
            int z) {
            int num = Terrain.ExtractContents(neighborValue);
            return BlocksManager.Blocks[num].IsFaceTransparent(subsystemTerrain, CellFace.OppositeFace(face), neighborValue);
        }

        public virtual int GetShadowStrength(int value) => Properties.Lighting.DefaultShadowStrength;

        public virtual int GetFaceTextureSlot(int face, int value) {
            int slot = face switch {
                4 => TopTextureSlot,
                5 => BottomTextureSlot,
                >= 0 and < 4 => SideTextureSlot,
                _ => -1
            };
            return slot >= 0 ? slot : DefaultTextureSlot;
        }

        public virtual string GetSoundMaterialName(SubsystemTerrain subsystemTerrain, int value) => Properties.Appearance.DefaultSoundMaterialName;

        /// <summary>
        ///     生成地形顶点(用于绘制放置的方块)
        /// </summary>
        /// <param name="generator"></param>
        /// <param name="geometry"></param>
        /// <param name="value"></param>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <param name="z"></param>
        public abstract void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, int value, int x, int y, int z);

        public virtual void GenerateTerrainVertices(BlockGeometryGenerator generator,
            TerrainGeometrySubset geometry,
            int value,
            int x,
            int y,
            int z) { }

        /// <summary>
        ///     绘制方块_用于绘制方块物品形态
        /// </summary>
        /// <param name="primitivesRenderer"></param>
        /// <param name="value"></param>
        /// <param name="color"></param>
        /// <param name="size"></param>
        /// <param name="matrix"></param>
        /// <param name="environmentData"></param>
        public abstract void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            int value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData);
        /// <summary>
        ///     独立即场景（掉落物/抛射物）绘制的容量需求自报：本方块一次绘制最多向哪些批次入队多少顶点/索引。
        ///     SubsystemPickables/SubsystemProjectiles 增删实体时据此记账，绘制前对共享批次一次性预扩容
        ///     （避免大批量入队在 DynamicArray 精确扩容策略下触发逐块 O(N²) 整段拷贝）。
        ///     返回 null 表示不参与预扩容（走原生逐块扩容行为）；需求必须与 DrawBlock 实际路径一致，
        ///     未自报的类保持默认（按六面体计，实际走 mesh 时仅多备容量无正确性问题）。
        /// </summary>
        public virtual BlockDrawDemand GetDrawDemand(int value, SubsystemTerrain subsystemTerrain) => BlockDrawDemand.Cube;

        /// <summary>
        ///     方块放置方向
        /// </summary>
        public virtual BlockPlacementData GetPlacementValue(SubsystemTerrain subsystemTerrain,
            ComponentMiner componentMiner,
            int value,
            TerrainRaycastResult raycastResult) {
            BlockPlacementData result = default;
            result.Value = value;
            result.CellFace = raycastResult.CellFace;
            return result;
        }

        public virtual string GetCraftingId(int value) => Properties.Item.CraftingId;

        public virtual int GetDisplayOrder(int value) => Properties.Catalog.Order;

        public virtual BlockPlacementData GetDigValue(SubsystemTerrain subsystemTerrain,
            ComponentMiner componentMiner,
            int value,
            int toolValue,
            TerrainRaycastResult raycastResult) {
            BlockPlacementData result = default;
            result.Value = 0;
            result.CellFace = raycastResult.CellFace;
            return result;
        }

        public virtual float GetRequiredToolLevel(int value) => Properties.Mining.RequiredToolLevel;

        public virtual void GetDropValues(SubsystemTerrain subsystemTerrain,
            int oldValue,
            int newValue,
            int toolLevel,
            List<BlockDropValue> dropValues,
            out bool showDebris) {
            BlockDropTable table = m_dropTable ?? BlockDropTable.Empty;
            showDebris = table.DefaultDebris ?? Properties.Appearance.DestructionDebrisScale > 0f;
            if (toolLevel >= GetRequiredToolLevel(oldValue)) {
                BlockDropOutcome outcome = table.Choose(Random);
                outcome.AddDrops(Random, dropValues, 0, stackItems: false, includeExperience: true);
                showDebris = outcome.Debris ?? showDebris;
            }
        }

        protected bool AddStateDrops(List<BlockDropValue> drops, int data, int fallbackContents = BuiltInBlocks.Air,
            Random random = null, bool includeExperience = true) {
            if (m_dropTable == null) {
                if (fallbackContents != BuiltInBlocks.Air) {
                    drops.Add(new BlockDropValue { Value = Terrain.MakeBlockValue(fallbackContents, 0, data), Count = 1 });
                }
                return true;
            }

            random ??= Random;
            BlockDropOutcome outcome = m_dropTable.Choose(random);
            outcome.AddDrops(random, drops, data, stackItems: true, includeExperience);
            return outcome.Debris ?? true;
        }

        public virtual int GetDamage(int value) {
            (int shift, int mask) = DamageField;
            return (Terrain.ExtractData(value) >> shift) & mask;
        }

        public virtual int SetDamage(int value, int damage) {
            (int shift, int mask) = DamageField;
            int data = Terrain.ExtractData(value);
            data = (data & ~(mask << shift)) | (Math.Clamp(damage, 0, mask) << shift);
            return Terrain.ReplaceData(value, data);
        }

        public virtual int GetDamageDestructionValue(int value) => BuiltInBlocks.Air;

        public virtual int GetRotPeriod(int value) => Properties.Food.DefaultRotPeriod;

        public virtual float GetSicknessProbability(int value) => Properties.Food.DefaultSicknessProbability;

        public virtual float GetMeleePower(int value) => Properties.Combat.DefaultMeleePower;

        public virtual float GetMeleeHitProbability(int value) => Properties.Combat.DefaultMeleeHitProbability;

        public virtual float GetProjectilePower(int value) => Properties.Combat.DefaultProjectilePower;

        public virtual float GetHeat(int value) => Properties.Fire.DefaultHeat;

        public virtual float GetBlockHealth(int value) {
            int dur = GetDurability(value);
            int dag = GetDamage(value);
            if (dur > 0) {
                return (dur - dag) / (float)dur;
            }
            return -1f;
        }

        public virtual int GetDurability(int value) => Properties.Tool.Durability;

        public virtual bool GetExplosionIncendiary(int value) => Properties.Explosion.DefaultExplosionIncendiary;

        public virtual Vector3 GetIconBlockOffset(int value, DrawBlockEnvironmentData environmentData) => Properties.Appearance.DefaultIconBlockOffset;

        public virtual Vector3 GetIconViewOffset(int value, DrawBlockEnvironmentData environmentData) => Properties.Appearance.DefaultIconViewOffset;

        public virtual float GetIconViewScale(int value, DrawBlockEnvironmentData environmentData) => Properties.Appearance.DefaultIconViewScale;

        public virtual BlockDebrisParticleSystem CreateDebrisParticleSystem(SubsystemTerrain subsystemTerrain,
            Vector3 position,
            int value,
            float strength) => new(subsystemTerrain, position, strength, Properties.Appearance.DestructionDebrisScale, Color.White, GetFaceTextureSlot(4, value));

        public virtual BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, int value) => m_defaultCollisionBoxes;

        public virtual BoundingBox[] GetCustomInteractionBoxes(SubsystemTerrain terrain, int value) => GetCustomCollisionBoxes(terrain, value);

        public virtual int GetEmittedLightAmount(int value) => Properties.Lighting.DefaultEmittedLightAmount;

        public virtual float GetNutritionalValue(int value) => Properties.Food.DefaultNutritionalValue;

        public virtual bool ShouldAvoid(int value) => false;

        public virtual bool ShouldAvoid(int value, ComponentPilot componentPilot) => ShouldAvoid(value);

        public virtual bool IsSwapAnimationNeeded(int oldValue, int newValue) => true;

        public virtual bool IsHeatBlocker(int value) => IsCollidable_(value);

        public virtual float? Raycast(Ray3 ray,
            SubsystemTerrain subsystemTerrain,
            int value,
            bool useInteractionBoxes,
            out int nearestBoxIndex,
            out BoundingBox nearestBox) {
            float? result = null;
            nearestBoxIndex = 0;
            nearestBox = default;
            BoundingBox[] array = useInteractionBoxes
                ? GetCustomInteractionBoxes(subsystemTerrain, value)
                : GetCustomCollisionBoxes(subsystemTerrain, value);
            for (int i = 0; i < array.Length; i++) {
                float? num = ray.Intersection(array[i]);
                if (num.HasValue
                    && (!result.HasValue || num.Value < result.Value)) {
                    nearestBoxIndex = i;
                    result = num;
                }
            }
            nearestBox = array[nearestBoxIndex];
            return result;
        }

        public virtual bool GetIsCollapsable(int value) => Properties.Physics.IsCollapsable;

        public virtual bool IsCollapseSupportBlock(SubsystemTerrain subsystemTerrain, int value) =>
            !IsFaceNonAttachable(subsystemTerrain, 4, value, 0);

        public virtual bool IsCollapseDestructibleBlock(int value) => true;

        public virtual bool IsMovableByPiston(int value, int pistonFace, int y, out bool isEnd) {
            isEnd = false;
            if (IsNonDuplicable_(value)) {
                return false;
            }
            if (IsCollidable_(value)) {
                return true;
            }
            return false;
        }

        public virtual bool IsBlockingPiston(int value) => IsCollidable_(value);

        public virtual bool IsSuitableForPlants(int value, int plantValue) => false;

        public virtual bool IsNonAttachable(int value) {
            if (Properties.Interaction.DefaultIsNonAttachable.HasValue) {
                return Properties.Interaction.DefaultIsNonAttachable.Value;
            }
            return IsTransparent_(value);
        }

        public virtual bool IsFaceNonAttachable(SubsystemTerrain subsystemTerrain, int face, int value, int attachBlockValue) {
            if (!IsCollidable_(value)
                || IsNonAttachable(value)) {
                return true;
            }
            return false;
        }

        public virtual bool ShouldBeAddedToProject(SubsystemBlocksManager subsystemBlocksManager) => true;

        public virtual bool CanBlockBeBuiltIntoFurniture(int value) => Properties.Interaction.CanBeBuiltIntoFurniture;

        public virtual int GetPriorityUse(int value, ComponentMiner componentMiner) =>
            componentMiner?.m_subsystemBlockBehaviors?.HasUseAction(Terrain.ExtractContents(value)) == true
                ? Properties.Interaction.PriorityUse
                : 0;

        public virtual int GetPriorityInteract(int value, ComponentMiner componentMiner) {
            if (componentMiner.m_subsystemTerrain != null
                && IsInteractive(componentMiner.m_subsystemTerrain, value)) {
                return Properties.Interaction.PriorityInteract;
            }
            return 0;
        }

        public virtual int GetPriorityPlace(int value, ComponentMiner componentMiner) {
            if (!IsPlaceable_(value)) {
                return 0;
            }
            return Properties.Interaction.PriorityPlace;
        }

        public virtual bool CanBeFiredByDispenser(int value) => true;

        public virtual RecipaediaDescriptionScreen GetBlockDescriptionScreen(int value) => RecipaediaDescriptionScreen.Default;

        public virtual RecipaediaRecipesScreen GetBlockRecipeScreen(int value) => RecipaediaRecipesScreen.Default;

        /// <summary>
        /// 获取默认纹理<br />
        /// 如果返回 null，将使用 SubsystemAnimatedTextures.AnimatedBlocksTexture
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public virtual Texture2D GetDefaultTexture(int value) => null;

        /// <summary>
        /// 获取此方块在家具中的渲染类型
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public virtual GeometrySubsetType GetFurnitureSubsetType(int value) => GeometrySubsetType.Opaque;

        /// <summary>
        /// 获取此方块在家具中的颜色
        /// </summary>
        /// <param name="value"></param>
        /// <param name="subsystemPalette"></param>
        /// <returns></returns>
        public virtual Color GetFurnitureColor(int value, SubsystemPalette subsystemPalette) {
            if (this is IPaintableBlock paintableBlock
                && subsystemPalette != null) {
                int? paintColor = paintableBlock.GetPaintColor(value);
                if (paintColor.HasValue) {
                    return subsystemPalette.GetColor(paintColor.Value);
                }
            }
            return Color.White;
        }

        /// <summary>
        /// 家具中此方块是否为发光体素（如火把、灯）。<br />
        /// 返回 true 时强制使用发光纹理槽 31。
        /// </summary>
        public virtual bool IsFurnitureEmissive(int value) => false;
    }
}
