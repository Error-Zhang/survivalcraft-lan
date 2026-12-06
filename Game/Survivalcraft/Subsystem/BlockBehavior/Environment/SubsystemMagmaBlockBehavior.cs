using Engine;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("MagmaBlockBehavior")]
    public class SubsystemMagmaBlockBehavior : SubsystemFluidBlockBehavior, IUpdateable {
        public Random m_random = new();

        public SubsystemFireBlockBehavior m_subsystemFireBlockBehavior;

        public SubsystemParticles m_subsystemParticles;

        public float m_soundVolume;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public SubsystemMagmaBlockBehavior() : base(null, false) { }

        public override void BindDependencies() {
            base.BindDependencies();
            m_fluidBlock ??= Registry.FluidBlocks[Registry.BuiltIn.Magma];
        }

        public virtual void Update(float dt) {
            if (SubsystemTime.PeriodicGameTimeEvent(2.0, 0.0)) {
                SpreadFluid();
            }
            if (SubsystemTime.PeriodicGameTimeEvent(1.0, 0.75)) {
                float num = float.MaxValue;
                foreach (Vector3 listenerPosition in SubsystemAudio.ListenerPositions) {
                    float? num2 = CalculateDistanceToFluid(listenerPosition, 8, false);
                    if (num2.HasValue
                        && num2.Value < num) {
                        num = num2.Value;
                    }
                }
                m_soundVolume = SubsystemAudio.CalculateVolume(num, 2f, 3.5f);
            }
            SubsystemAmbientSounds.MagmaSoundVolume = MathUtils.Max(SubsystemAmbientSounds.MagmaSoundVolume, m_soundVolume);
        }

        public override void OnBlockAdded(long value, long oldValue, int x, int y, int z) {
            base.OnBlockAdded(value, oldValue, x, y, z);
            for (int i = -1; i <= 1; i++) {
                for (int j = -1; j <= 1; j++) {
                    for (int k = -1; k <= 1; k++) {
                        ApplyMagmaNeighborhoodEffect(x + i, y + j, z + k);
                    }
                }
            }
        }

        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) {
            base.OnNeighborBlockChanged(x, y, z, neighborX, neighborY, neighborZ);
            ApplyMagmaNeighborhoodEffect(neighborX, neighborY, neighborZ);
        }

        public override bool OnFluidInteract(long interactValue, int x, int y, int z, long fluidValue) {
            if (Registry.Blocks[Terrain.ExtractContents(interactValue)] is WaterBlock) {
                SubsystemAudio.PlayRandomSound("Audio/Sizzles", 1f, m_random.Float(-0.1f, 0.1f), new Vector3(x, y, z), 5f, true);
                SubsystemTerrain.DestroyCell(
                    0,
                    x,
                    y,
                    z,
                    0,
                    false,
                    false
                );
                Set(x, y, z, 67);
                return true;
            }
            return base.OnFluidInteract(interactValue, x, y, z, fluidValue);
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemFireBlockBehavior = Project.FindSubsystem<SubsystemFireBlockBehavior>(true);
            m_subsystemParticles = Project.FindSubsystem<SubsystemParticles>(true);
        }

        public void ApplyMagmaNeighborhoodEffect(int x, int y, int z) {
            m_subsystemFireBlockBehavior.SetCellOnFire(x, y, z, 1f);
            switch (SubsystemTerrain.Terrain.GetCellContents(x, y, z)) {
                case int blockIndex when blockIndex == Registry.BuiltIn.Snow || blockIndex == Registry.BuiltIn.Ice:
                    SubsystemTerrain.DestroyCell(
                        0,
                        x,
                        y,
                        z,
                        0,
                        false,
                        false
                    );
                    m_subsystemParticles.AddParticleSystem(new BurntDebrisParticleSystem(SubsystemTerrain, new Vector3(x + 0.5f, y + 1, z + 0.5f)));
                    break;
                case int blockIndex when blockIndex == Registry.BuiltIn.Grass:
                    SubsystemTerrain.ChangeCell(x, y, z, Registry.BuiltIn.Dirt);
                    m_subsystemParticles.AddParticleSystem(new BurntDebrisParticleSystem(SubsystemTerrain, new Vector3(x + 0.5f, y + 1, z + 0.5f)));
                    break;
            }
        }
    }
}
