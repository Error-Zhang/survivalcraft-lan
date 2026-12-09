using System.Collections.Immutable;
using Engine;

namespace Game {
    [AttributeUsage(AttributeTargets.Property)]
    internal sealed class BlockConfigAttribute : Attribute { }

    public sealed class BlockProperties {
        internal static BlockProperties Default { get; } = new();

        [BlockConfig]
        public CatalogSettings Catalog { get; init; } = new();

        [BlockConfig]
        public AppearanceSettings Appearance { get; } = new();

        [BlockConfig]
        public InteractionSettings Interaction { get; } = new();

        [BlockConfig]
        public PhysicsSettings Physics { get; } = new();

        [BlockConfig]
        public LightingSettings Lighting { get; } = new();

        [BlockConfig]
        public MiningSettings Mining { get; } = new();

        [BlockConfig]
        public ItemSettings Item { get; } = new();

        [BlockConfig]
        public ToolSettings Tool { get; } = new();

        [BlockConfig]
        public CombatSettings Combat { get; } = new();

        [BlockConfig]
        public FireSettings Fire { get; } = new();

        [BlockConfig]
        public ExplosionSettings Explosion { get; } = new();

        [BlockConfig]
        public FoodSettings Food { get; } = new();

        public sealed class CatalogSettings {
            public string DefaultDisplayName { get; init; } = string.Empty;
            public int DefaultCreativeData { get; init; }
            public string DefaultDescription { get; init; } = string.Empty;
            public string Category { get; init; } = string.Empty;
            public int Order { get; init; } = int.MaxValue;
        }

        public sealed class AppearanceSettings {
            public bool IsTransparent { get; init; }
            public bool GenerateFacesForSameNeighbors { get; init; }
            public float DestructionDebrisScale { get; init; } = 1f;
            public Vector3 DefaultIconBlockOffset { get; init; } = Vector3.Zero;
            public Vector3 DefaultIconViewOffset { get; init; } = new(1f);
            public float DefaultIconViewScale { get; init; } = 1f;
            public float FirstPersonScale { get; init; } = 1f;
            public Vector3 FirstPersonOffset { get; init; } = Vector3.Zero;
            public Vector3 FirstPersonRotation { get; init; } = Vector3.Zero;
            public float InHandScale { get; init; } = 1f;
            public Vector3 InHandOffset { get; init; } = Vector3.Zero;
            public Vector3 InHandRotation { get; init; } = Vector3.Zero;
            public string DefaultSoundMaterialName { get; init; }
        }

        public sealed class InteractionSettings {
            public ImmutableArray<string> Behaviors { get; init; } = [];
            public bool IsPlaceable { get; init; } = true;
            public bool IsPlacementTransparent { get; init; }
            public bool DefaultIsInteractive { get; init; }
            public bool IsEditable { get; init; }
            public bool IsGatherable { get; init; }
            public float SleepSuitability { get; init; }
            public bool CanBeBuiltIntoFurniture { get; init; }
            public bool? DefaultIsNonAttachable { get; init; }
            public int PriorityUse { get; init; } = 3000;
            public int PriorityInteract { get; init; } = 2000;
            public int PriorityPlace { get; init; } = 1000;
        }

        public sealed class PhysicsSettings {
            public bool IsCollidable { get; init; } = true;
            public bool HasCollisionBehavior { get; init; }
            public bool KillsWhenStuck { get; init; }
            public bool IsFluidBlocker { get; init; } = true;
            public float FrictionFactor { get; init; } = 1f;
            public float Density { get; init; } = 4f;
            public bool NoAutoJump { get; init; }
            public bool NoSmoothRise { get; init; }
            public bool IsCollapsable { get; init; }
        }

        public sealed class LightingSettings {
            public int DefaultShadowStrength { get; init; }
            public int LightAttenuation { get; init; }
            public int DefaultEmittedLightAmount { get; init; }
            public float ObjectShadowStrength { get; init; }
        }

        public sealed class MiningSettings {
            public bool IsDiggingTransparent { get; init; }
            public BlockDigMethod DigMethod { get; init; }
            public float DigResilience { get; init; } = 1f;
            public int RequiredToolLevel { get; init; }
        }

        public sealed class ItemSettings {
            public string CraftingId { get; init; } = string.Empty;
            public int MaxStacking { get; init; } = 40;
            public bool IsNonDuplicable { get; init; }
        }

        public sealed class ToolSettings {
            public float ShovelPower { get; init; } = 1f;
            public float QuarryPower { get; init; } = 1f;
            public float HackPower { get; init; } = 1f;
            public int ToolLevel { get; init; }
            public int PlayerLevelRequired { get; init; } = 1;
            public int Durability { get; init; } = -1;
        }

        public sealed class CombatSettings {
            public float DefaultMeleePower { get; init; } = 1f;
            public float DefaultMeleeHitProbability { get; init; } = 0.66f;
            public float DefaultProjectilePower { get; init; } = 1f;
            public float ProjectileResilience { get; init; } = 1f;
            public bool IsAimable { get; init; }
            public bool IsStickable { get; init; }
            public bool AlignToVelocity { get; init; }
            public float ProjectileSpeed { get; init; } = 15f;
            public float ProjectileDamping { get; init; } = 0.8f;
            public float ProjectileTipOffset { get; init; }
            public bool DisintegratesOnHit { get; init; }
            public float ProjectileStickProbability { get; init; }
        }

        public sealed class FireSettings {
            public float FuelHeatLevel { get; init; }
            public float FuelFireDuration { get; init; }
            public float DefaultHeat { get; init; }
            public float FireDuration { get; init; }
        }

        public sealed class ExplosionSettings {
            public float ExplosionResilience { get; init; }
            public float DefaultExplosionPressure { get; init; }
            public bool DefaultExplosionIncendiary { get; init; }
            public bool ExplosionKeepsPickables { get; init; }
        }

        public sealed class FoodSettings {
            public float Energy { get; init; }
            public float Water { get; init; }
            public float Salt { get; init; }
            public float Satiety { get; init; }
            public float Nutrition { get; init; }
            public float Safety { get; init; } = 1f;
            public float SpoilRate { get; init; }
            public float Mass { get; init; } = 1f;
            public float ConsumeTime { get; init; } = 1f;
            public string Tags { get; init; } = string.Empty;
        }
    }
}
