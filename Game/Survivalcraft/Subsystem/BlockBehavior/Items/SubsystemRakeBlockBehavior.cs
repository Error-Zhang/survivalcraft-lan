using Engine;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("RakeBlockBehavior")]
    public class SubsystemRakeBlockBehavior : SubsystemBlockBehavior {
        public SubsystemTerrain m_subsystemTerrain;

        public SubsystemParticles m_subsystemParticles;

        public SubsystemAudio m_subsystemAudio;

        public override bool OnUse(Ray3 ray, ComponentMiner componentMiner) {
            TerrainRaycastResult? terrainRaycastResult = componentMiner.Raycast<TerrainRaycastResult>(ray, RaycastMode.Interaction);
            if (terrainRaycastResult.HasValue) {
                bool raked = false;
                if (terrainRaycastResult.Value.CellFace.Face == 4) {
                    long cellValue = m_subsystemTerrain.Terrain.GetCellValue(
                        terrainRaycastResult.Value.CellFace.X,
                        terrainRaycastResult.Value.CellFace.Y,
                        terrainRaycastResult.Value.CellFace.Z
                    );
                    int num = Terrain.ExtractContents(cellValue);
                    BlockRegistrySnapshot registry = Registry;
                    Block block = registry.Blocks[num];
                    switch (num) {
                        case int blockIndex when blockIndex == registry.BuiltIn.Dirt: {
                                long value2 = Terrain.ReplaceContents(cellValue, registry.BuiltIn.Soil);
                                m_subsystemTerrain.ChangeCell(
                                    terrainRaycastResult.Value.CellFace.X,
                                    terrainRaycastResult.Value.CellFace.Y,
                                    terrainRaycastResult.Value.CellFace.Z,
                                    value2
                                );
                                m_subsystemAudio.PlayRandomSound(
                                    "Audio/Impacts/Dirt",
                                    0.5f,
                                    0f,
                                    new Vector3(
                                        terrainRaycastResult.Value.CellFace.X,
                                        terrainRaycastResult.Value.CellFace.Y,
                                        terrainRaycastResult.Value.CellFace.Z
                                    ),
                                    3f,
                                    true
                                );
                                Vector3 position2 = new(
                                    terrainRaycastResult.Value.CellFace.X + 0.5f,
                                    terrainRaycastResult.Value.CellFace.Y + 1.25f,
                                    terrainRaycastResult.Value.CellFace.Z + 0.5f
                                );
                                m_subsystemParticles.AddParticleSystem(block.CreateDebrisParticleSystem(m_subsystemTerrain, position2, cellValue, 0.5f));
                                raked = true;
                                break;
                            }
                        case int blockIndex when blockIndex == registry.BuiltIn.Grass: {
                                long value = Terrain.ReplaceContents(cellValue, registry.BuiltIn.Dirt);
                                m_subsystemTerrain.ChangeCell(
                                    terrainRaycastResult.Value.CellFace.X,
                                    terrainRaycastResult.Value.CellFace.Y,
                                    terrainRaycastResult.Value.CellFace.Z,
                                    value
                                );
                                m_subsystemAudio.PlayRandomSound(
                                    "Audio/Impacts/Plant",
                                    0.5f,
                                    0f,
                                    new Vector3(
                                        terrainRaycastResult.Value.CellFace.X,
                                        terrainRaycastResult.Value.CellFace.Y,
                                        terrainRaycastResult.Value.CellFace.Z
                                    ),
                                    3f,
                                    true
                                );
                                Vector3 position = new(
                                    terrainRaycastResult.Value.CellFace.X + 0.5f,
                                    terrainRaycastResult.Value.CellFace.Y + 1.2f,
                                    terrainRaycastResult.Value.CellFace.Z + 0.5f
                                );
                                m_subsystemParticles.AddParticleSystem(block.CreateDebrisParticleSystem(m_subsystemTerrain, position, cellValue, 0.75f));
                                raked = true;
                                break;
                            }
                    }
                }
                if (raked) {
                    componentMiner.DamageActiveTool(1);
                }
                return raked;
            }
            return false;
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemParticles = Project.FindSubsystem<SubsystemParticles>(true);
            m_subsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
        }
    }
}
