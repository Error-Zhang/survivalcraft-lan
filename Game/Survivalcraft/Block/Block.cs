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
        public BlockTextureSlots Textures { get; } = new();

        protected internal BlockDropTable Drops { get; internal set; } = BlockDropTable.Empty;

        internal virtual double GetExpectedDropExperience(int value) => Drops.ExpectedExperience;

        public Random Random = new();

        public static BoundingBox[] m_defaultCollisionBoxes = [new(Vector3.Zero, Vector3.One)];
        public virtual float GetDensity(int value) => Properties.Physics.Density;

        public virtual float GetFirstPersonScale(int value) => Properties.Appearance.FirstPersonScale;

        protected virtual BlockDamageLayout DamageLayout => BlockDamageLayout.Default;

        public virtual void Initialize() => ValidateDurability(Properties.Tool.Durability, ResourceId ?? GetType().Name);

        internal void ValidateDurability(int durability, string location) => DamageLayout.ValidateDurability(durability, location);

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

        /// <summary>返回物品贴图每行的槽位数。</summary>
        public virtual int GetTextureSlotCount(int value) => 16;

        public virtual bool IsEditable_(int value) => Properties.Interaction.IsEditable;

        public virtual bool IsAimable_(int value) => Properties.Combat.IsAimable;

        public virtual int GetToolLevel(int value) => Properties.Tool.ToolLevel;

        public virtual bool IsCollidable_(int value) => Properties.Physics.IsCollidable;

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

        public virtual bool IsFaceTransparent(SubsystemTerrain subsystemTerrain, int face, int value) => Properties.Appearance.IsTransparent;

        public virtual bool ShouldGenerateFace(SubsystemTerrain subsystemTerrain,
            int face,
            int value,
            int neighborValue,
            int x,
            int y,
            int z) {
            int num = Terrain.ExtractContents(neighborValue);
            return BlockRegistry.Current.Blocks[num].IsFaceTransparent(subsystemTerrain, CellFace.OppositeFace(face), neighborValue);
        }

        public virtual int GetShadowStrength(int value) => Properties.Lighting.DefaultShadowStrength;

        public virtual int GetFaceTextureSlot(int face, int value) => Textures.GetFaceSlot(face);

        public virtual string GetSoundMaterialName(SubsystemTerrain subsystemTerrain, int value) => Properties.Appearance.DefaultSoundMaterialName;

        public abstract void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, int value, int x, int y, int z);

        public virtual void GenerateTerrainVertices(BlockGeometryGenerator generator,
            TerrainGeometrySubset geometry,
            int value,
            int x,
            int y,
            int z) { }

        /// <summary>绘制手持、背包或世界中的物品外观。</summary>
        public abstract void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            int value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData);

        /// <summary>报告 DrawBlock 使用的批次及容量。返回 null 时由批次按需扩容。</summary>
        public virtual BlockDrawDemand GetDrawDemand(int value, SubsystemTerrain subsystemTerrain) => BlockDrawDemand.Cube;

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
            out bool showDebris) =>
            showDebris = Drops.Roll(Random, toolLevel, GetRequiredToolLevel(oldValue), Properties.Appearance.DestructionDebrisScale > 0f, dropValues);

        public virtual int GetDamage(int value) => DamageLayout.Read(value);

        public virtual int SetDamage(int value, int damage) => DamageLayout.Write(value, damage);

        public virtual int GetDamageDestructionValue(int value) => BuiltInBlocks.Air;

        public virtual float GetMeleePower(int value) => Properties.Combat.DefaultMeleePower;

        public virtual float GetMeleeHitProbability(int value) => Properties.Combat.DefaultMeleeHitProbability;

        public virtual float GetProjectilePower(int value) => Properties.Combat.DefaultProjectilePower;

        public virtual float GetHeat(int value) => Properties.Fire.DefaultHeat;

        public virtual float GetBlockHealth(int value) => BlockDurability.GetHealth(GetDurability(value), GetDamage(value));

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

        public virtual bool ShouldAvoid(int value) => false;

        public virtual bool ShouldAvoid(int value, ComponentPilot componentPilot) => ShouldAvoid(value);

        public virtual bool IsSwapAnimationNeeded(int oldValue, int newValue) => true;

        public virtual bool IsHeatBlocker(int value) => IsCollidable_(value);

        public virtual bool GetIsCollapsable(int value) => Properties.Physics.IsCollapsable;

        public virtual bool IsCollapseSupportBlock(SubsystemTerrain subsystemTerrain, int value) =>
            !IsFaceNonAttachable(subsystemTerrain, 4, value, 0);

        public virtual bool IsCollapseDestructibleBlock(int value) => true;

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

        public virtual bool CanBeFiredByDispenser(int value) => true;


        /// <summary>返回 null 时使用世界的动态方块图集。</summary>
        public virtual Texture2D GetDefaultTexture(int value) => null;

    }
}
