using Engine;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("ElectricBlockBehavior")]
    public class SubsystemElectricBlockBehavior : SubsystemBlockBehavior {
        public SubsystemElectricity m_subsystemElectricity;

        public override void OnBlockGenerated(long value, int x, int y, int z, bool isLoaded) {
            m_subsystemElectricity.OnElectricElementBlockGenerated(x, y, z);
        }

        public override void OnBlockAdded(long value, long oldValue, int x, int y, int z) {
            m_subsystemElectricity.OnElectricElementBlockAdded(x, y, z);
        }

        public override void OnBlockRemoved(long value, long newValue, int x, int y, int z) {
            m_subsystemElectricity.OnElectricElementBlockRemoved(x, y, z);
        }

        public override void OnBlockModified(long value, long oldValue, int x, int y, int z) {
            m_subsystemElectricity.OnElectricElementBlockModified(x, y, z);
        }

        public override void OnBlockStartMoving(long value, long newValue, int x, int y, int z, MovingBlock movingBlock) {
            m_subsystemElectricity.m_pointsToUpdate[new Point3(x, y, z)] = true;
        }

        public override void OnBlockStopMoving(long value, long oldValue, int x, int y, int z, MovingBlock movingBlock) {
            m_subsystemElectricity.m_pointsToUpdate[new Point3(x, y, z)] = true;
        }

        public override void OnChunkDiscarding(TerrainColumn chunk) {
            m_subsystemElectricity.OnChunkDiscarding(chunk);
        }

        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) {
            for (int i = 0; i < 6; i++) {
                m_subsystemElectricity.GetElectricElement(x, y, z, i)
                    ?.OnNeighborBlockChanged(new CellFace(x, y, z, i), neighborX, neighborY, neighborZ);
            }
        }

        public override bool OnInteract(TerrainRaycastResult raycastResult, ComponentMiner componentMiner) {
            int x = raycastResult.CellFace.X;
            int y = raycastResult.CellFace.Y;
            int z = raycastResult.CellFace.Z;
            for (int i = 0; i < 6; i++) {
                ElectricElement electricElement = m_subsystemElectricity.GetElectricElement(x, y, z, i);
                if (electricElement != null) {
                    return electricElement.OnInteract(raycastResult, componentMiner);
                }
            }
            return false;
        }

        public override void OnCollide(CellFace cellFace, float velocity, ComponentBody componentBody) {
            int x = cellFace.X;
            int y = cellFace.Y;
            int z = cellFace.Z;
            int num = 0;
            ElectricElement electricElement;
            while (true) {
                if (num < 6) {
                    electricElement = m_subsystemElectricity.GetElectricElement(x, y, z, num);
                    if (electricElement != null) {
                        break;
                    }
                    num++;
                    continue;
                }
                return;
            }
            electricElement.OnCollide(cellFace, velocity, componentBody);
        }

        public override void OnHitByProjectile(CellFace cellFace, WorldItem worldItem) {
            int x = cellFace.X;
            int y = cellFace.Y;
            int z = cellFace.Z;
            int num = 0;
            ElectricElement electricElement;
            while (true) {
                if (num < 6) {
                    electricElement = m_subsystemElectricity.GetElectricElement(x, y, z, num);
                    if (electricElement != null) {
                        break;
                    }
                    num++;
                    continue;
                }
                return;
            }
            electricElement.OnHitByProjectile(cellFace, worldItem);
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemElectricity = Project.FindSubsystem<SubsystemElectricity>(true);
        }
    }
}