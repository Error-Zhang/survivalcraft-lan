using Engine;
using Engine.Graphics;

namespace Game {
    public abstract class Block {
        public int BlockIndex { get; internal set; }

        public virtual string ResourceId => RegisteredResourceId;

        internal string RegisteredResourceId { get; set; }

        public BlockProperties Properties { get; internal set; } = BlockProperties.Default;

        public virtual bool IsIndexDynamic => true;
        public virtual Vector3 GetFirstPersonOffset(long value) => Properties.Appearance.FirstPersonOffset;

        public virtual Vector3 GetFirstPersonRotation(long value) => Properties.Appearance.FirstPersonRotation;
        public virtual float GetInHandScale(long value) => Properties.Appearance.InHandScale;
        public virtual Vector3 GetInHandOffset(long value) => Properties.Appearance.InHandOffset;
        public virtual Vector3 GetInHandRotation(long value) => Properties.Appearance.InHandRotation;
        public BlockTextureSlots Textures { get; } = new();

        protected internal BlockDropTable Drops { get; internal set; } = BlockDropTable.Empty;

        internal virtual double GetExpectedDropExperience(long value) => Drops.ExpectedExperience;

        public Random Random = new();

        public static BoundingBox[] m_defaultCollisionBoxes = [new(Vector3.Zero, Vector3.One)];
        public virtual float GetDensity(long value) => Properties.Physics.Density;

        public virtual float GetFirstPersonScale(long value) => Properties.Appearance.FirstPersonScale;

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

        public virtual Texture2D GetDiggingCrackingTexture(ComponentMiner miner, float digProgress, long value, Texture2D[] defaultCrackTextures) {
            int num2 = Math.Clamp((int)(digProgress * 8f), 0, 7);
            return defaultCrackTextures[num2];
        }

        public virtual bool GetIsDiggingTransparent(long value) => Properties.Mining.IsDiggingTransparent;

        public virtual float GetObjectShadowStrength(long value) => Properties.Lighting.ObjectShadowStrength;

        public virtual float GetFuelHeatLevel(long value) => Properties.Fire.FuelHeatLevel;

        public virtual float GetExplosionResilience(long value) => Properties.Explosion.ExplosionResilience;

        public virtual float GetExplosionPressure(long value) => Properties.Explosion.DefaultExplosionPressure;

        public virtual int GetMaxStacking(long value) => Properties.Item.MaxStacking;

        public virtual float GetFuelFireDuration(long value) => Properties.Fire.FuelFireDuration;

        public virtual float GetProjectileResilience(long value) => Properties.Combat.ProjectileResilience;
        public virtual float GetFireDuration(long value) => Properties.Fire.FireDuration;

        public virtual float GetProjectileStickProbability(long value) => Properties.Combat.ProjectileStickProbability;

        public virtual bool MatchCrafingId(string CraftId) => CraftId == Properties.Item.CraftingId;

        public virtual int GetPlayerLevelRequired(long value) => Properties.Tool.PlayerLevelRequired;

        public virtual bool HasCollisionBehavior_(long value) => Properties.Physics.HasCollisionBehavior;

        public virtual string GetDisplayName(SubsystemTerrain subsystemTerrain, long value) {
            int data = Terrain.ExtractData(value);
            if (TryGetLocalizedText(data, "DisplayName", out string result)) {
                return result;
            }
            return Properties.Catalog.DefaultDisplayName;
        }

        /// <summary>返回物品贴图每行的槽位数。</summary>
        public virtual int GetTextureSlotCount(long value) => 16;

        public virtual bool IsEditable_(long value) => Properties.Interaction.IsEditable;

        public virtual bool IsAimable_(long value) => Properties.Combat.IsAimable;

        public virtual int GetToolLevel(long value) => Properties.Tool.ToolLevel;

        public virtual bool IsCollidable_(long value) => Properties.Physics.IsCollidable;

        public virtual bool GetIsCollidable(ComponentBody componentBody, long value) => IsCollidable_(value);

        public virtual bool IsTransparent_(long value) => Properties.Appearance.IsTransparent;

        public virtual bool GenerateFacesForSameNeighbors_(long value) => Properties.Appearance.GenerateFacesForSameNeighbors;

        public virtual bool IsFluidBlocker_(long value) => Properties.Physics.IsFluidBlocker;

        public virtual bool IsGatherable_(long value) => Properties.Interaction.IsGatherable;

        public virtual bool IsNonDuplicable_(long value) => Properties.Item.IsNonDuplicable;

        public virtual bool IsPlaceable_(long value) => Properties.Interaction.IsPlaceable;


        public virtual bool IsPlacementTransparent_(long value) => Properties.Interaction.IsPlacementTransparent;

        public virtual bool IsStickable_(long value) => Properties.Combat.IsStickable;

        public virtual float GetProjectileSpeed(long value) => Properties.Combat.ProjectileSpeed;

        public virtual float GetProjectileDamping(long value) => Properties.Combat.ProjectileDamping;

        public virtual string GetDescription(long value) {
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

        public virtual string GetCategory(long value) => Properties.Catalog.Category;

        public virtual float GetDigResilience(long value) => Properties.Mining.DigResilience;

        public virtual BlockDigMethod GetBlockDigMethod(long value) => Properties.Mining.DigMethod;

        public virtual float GetShovelPower(long value) => Properties.Tool.ShovelPower;

        public virtual float GetQuarryPower(long value) => Properties.Tool.QuarryPower;

        public virtual float GetHackPower(long value) => Properties.Tool.HackPower;

        public virtual IEnumerable<long> GetCreativeValues() {
            if (Properties.Catalog.DefaultCreativeData >= 0) {
                yield return Terrain.ReplaceContents(Terrain.ReplaceData(0, Properties.Catalog.DefaultCreativeData), BlockIndex);
            }
        }

        public virtual bool GetAlignToVelocity(long value) => Properties.Combat.AlignToVelocity;

        public virtual bool IsInteractive(SubsystemTerrain subsystemTerrain, long value) => Properties.Interaction.DefaultIsInteractive;

        public virtual bool IsFaceTransparent(SubsystemTerrain subsystemTerrain, int face, long value) => Properties.Appearance.IsTransparent;

        public virtual bool ShouldGenerateFace(SubsystemTerrain subsystemTerrain,
            int face,
            long value,
            long neighborValue,
            int x,
            int y,
            int z) {
            int num = Terrain.ExtractContents(neighborValue);
            return BlockRegistry.Current.Blocks[num].IsFaceTransparent(subsystemTerrain, CellFace.OppositeFace(face), neighborValue);
        }

        public virtual int GetShadowStrength(long value) => Properties.Lighting.DefaultShadowStrength;

        public virtual int GetFaceTextureSlot(int face, long value) => Textures.GetFaceSlot(face);

        public virtual string GetSoundMaterialName(SubsystemTerrain subsystemTerrain, long value) => Properties.Appearance.DefaultSoundMaterialName;

        public abstract void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z);

        public virtual void GenerateTerrainVertices(BlockGeometryGenerator generator,
            TerrainGeometrySubset geometry,
            long value,
            int x,
            int y,
            int z) { }

        /// <summary>绘制手持、背包或世界中的物品外观。</summary>
        public abstract void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData);

        /// <summary>报告 DrawBlock 使用的批次及容量。返回 null 时由批次按需扩容。</summary>
        public virtual BlockDrawDemand GetDrawDemand(long value, SubsystemTerrain subsystemTerrain) => BlockDrawDemand.Cube;

        public virtual BlockPlacementData GetPlacementValue(SubsystemTerrain subsystemTerrain,
            ComponentMiner componentMiner,
            long value,
            TerrainRaycastResult raycastResult) {
            BlockPlacementData result = default;
            result.Value = value;
            result.CellFace = raycastResult.CellFace;
            return result;
        }

        public virtual string GetCraftingId(long value) => Properties.Item.CraftingId;

        public virtual int GetDisplayOrder(long value) => Properties.Catalog.Order;

        public virtual BlockPlacementData GetDigValue(SubsystemTerrain subsystemTerrain,
            ComponentMiner componentMiner,
            long value,
            long toolValue,
            TerrainRaycastResult raycastResult) {
            BlockPlacementData result = default;
            result.Value = 0;
            result.CellFace = raycastResult.CellFace;
            return result;
        }

        public virtual float GetRequiredToolLevel(long value) => Properties.Mining.RequiredToolLevel;

        public virtual void GetDropValues(SubsystemTerrain subsystemTerrain,
            long oldValue,
            long newValue,
            int toolLevel,
            List<BlockDropValue> dropValues,
            out bool showDebris) =>
            showDebris = Drops.Roll(
                subsystemTerrain.RuntimeServices.BlockRegistry,
                Random,
                toolLevel,
                GetRequiredToolLevel(oldValue),
                Properties.Appearance.DestructionDebrisScale > 0f,
                dropValues
            );

        public virtual int GetDamage(long value) => DamageLayout.Read(value);

        public virtual long SetDamage(long value, int damage) => DamageLayout.Write(value, damage);

        public virtual long GetDamageDestructionValue(long value) => BuiltInBlocks.Air;

        public virtual float GetMeleePower(long value) => Properties.Combat.DefaultMeleePower;

        public virtual float GetMeleeHitProbability(long value) => Properties.Combat.DefaultMeleeHitProbability;

        public virtual float GetProjectilePower(long value) => Properties.Combat.DefaultProjectilePower;

        public virtual float GetHeat(long value) => Properties.Fire.DefaultHeat;

        public virtual float GetBlockHealth(long value) => BlockDurability.GetHealth(GetDurability(value), GetDamage(value));

        public virtual int GetDurability(long value) => Properties.Tool.Durability;

        public virtual bool GetExplosionIncendiary(long value) => Properties.Explosion.DefaultExplosionIncendiary;

        public virtual Vector3 GetIconBlockOffset(long value, DrawBlockEnvironmentData environmentData) => Properties.Appearance.DefaultIconBlockOffset;

        public virtual Vector3 GetIconViewOffset(long value, DrawBlockEnvironmentData environmentData) => Properties.Appearance.DefaultIconViewOffset;

        public virtual float GetIconViewScale(long value, DrawBlockEnvironmentData environmentData) => Properties.Appearance.DefaultIconViewScale;

        public virtual BlockDebrisParticleSystem CreateDebrisParticleSystem(SubsystemTerrain subsystemTerrain,
            Vector3 position,
            long value,
            float strength) => new(subsystemTerrain, position, strength, Properties.Appearance.DestructionDebrisScale, Color.White, GetFaceTextureSlot(4, value));

        public virtual BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, long value) => m_defaultCollisionBoxes;

        public virtual BoundingBox[] GetCustomInteractionBoxes(SubsystemTerrain terrain, long value) => GetCustomCollisionBoxes(terrain, value);

        public virtual int GetEmittedLightAmount(long value) => Properties.Lighting.DefaultEmittedLightAmount;

        public virtual bool ShouldAvoid(long value) => false;

        public virtual bool ShouldAvoid(long value, ComponentPilot componentPilot) => ShouldAvoid(value);

        public virtual bool IsSwapAnimationNeeded(long oldValue, long newValue) => true;

        public virtual bool IsHeatBlocker(long value) => IsCollidable_(value);

        public virtual bool GetIsCollapsable(long value) => Properties.Physics.IsCollapsable;

        public virtual bool IsCollapseSupportBlock(SubsystemTerrain subsystemTerrain, long value) =>
            !IsFaceNonAttachable(subsystemTerrain, 4, value, 0);

        public virtual bool IsCollapseDestructibleBlock(long value) => true;

        public virtual bool IsNonAttachable(long value) {
            if (Properties.Interaction.DefaultIsNonAttachable.HasValue) {
                return Properties.Interaction.DefaultIsNonAttachable.Value;
            }
            return IsTransparent_(value);
        }

        public virtual bool IsFaceNonAttachable(SubsystemTerrain subsystemTerrain, int face, long value, long attachBlockValue) {
            if (!IsCollidable_(value)
                || IsNonAttachable(value)) {
                return true;
            }
            return false;
        }

        public virtual bool ShouldBeAddedToProject(SubsystemBlocksManager subsystemBlocksManager) => true;

        public virtual bool CanBlockBeBuiltIntoFurniture(long value) => Properties.Interaction.CanBeBuiltIntoFurniture;

        public virtual bool CanBeFiredByDispenser(long value) => true;


        /// <summary>返回 null 时使用世界的动态方块图集。</summary>
        public virtual Texture2D GetDefaultTexture(long value) => null;

    }
}
