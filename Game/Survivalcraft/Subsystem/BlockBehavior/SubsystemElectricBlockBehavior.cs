using Engine;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("ElectricBlockBehavior")]
    public class SubsystemElectricBlockBehavior : SubsystemBlockBehavior {
        public SubsystemElectricity m_subsystemElectricity;

        public override int[] HandledBlocks => [
            BuiltInBlocks.Wire,
            BuiltInBlocks.NotGate,
            BuiltInBlocks.AndGate,
            BuiltInBlocks.OrGate,
            BuiltInBlocks.XorGate,
            BuiltInBlocks.NandGate,
            BuiltInBlocks.NorGate,
            BuiltInBlocks.DelayGate,
            BuiltInBlocks.AdjustableDelayGate,
            BuiltInBlocks.SrLatch,
            BuiltInBlocks.RandomGenerator,
            BuiltInBlocks.DigitalToAnalogConverter,
            BuiltInBlocks.AnalogToDigitalConverter,
            BuiltInBlocks.SoundGenerator,
            BuiltInBlocks.Battery,
            BuiltInBlocks.Lightbulb,
            BuiltInBlocks.Switch,
            BuiltInBlocks.Button,
            BuiltInBlocks.Counter,
            BuiltInBlocks.RealTimeClock,
            BuiltInBlocks.MemoryBank,
            BuiltInBlocks.TruthTableCircuit,
            BuiltInBlocks.PressurePlate,
            BuiltInBlocks.Photodiode,
            BuiltInBlocks.MotionDetector,
            BuiltInBlocks.Led,
            BuiltInBlocks.MulticoloredLed,
            BuiltInBlocks.OneLed,
            BuiltInBlocks.FourLed,
            BuiltInBlocks.SevenSegmentDisplay,
            BuiltInBlocks.WoodenDoor,
            BuiltInBlocks.IronDoor,
            BuiltInBlocks.CellDoor,
            BuiltInBlocks.WoodenTrapdoor,
            BuiltInBlocks.CellTrapdoor,
            BuiltInBlocks.WoodenFenceGate,
            BuiltInBlocks.IronFenceGate,
            BuiltInBlocks.SpikedPlank,
            BuiltInBlocks.ChristmasTree,
            BuiltInBlocks.WoodenPostedSign,
            BuiltInBlocks.WoodenAttachedSign,
            BuiltInBlocks.IronPostedSign,
            BuiltInBlocks.IronAttachedSign,
            BuiltInBlocks.SmallGunpowderKeg,
            BuiltInBlocks.MediumGunpowderKeg,
            BuiltInBlocks.LargeGunpowderKeg,
            BuiltInBlocks.SmallIncendiaryKeg,
            BuiltInBlocks.MediumIncendiaryKeg,
            BuiltInBlocks.LargeIncendiaryKeg,
            BuiltInBlocks.Detonator,
            BuiltInBlocks.WireThroughPlanks,
            BuiltInBlocks.WireThroughStone,
            BuiltInBlocks.WireThroughBricks,
            BuiltInBlocks.WireThroughSemiconductor,
            BuiltInBlocks.WireThroughCobblestone,
            BuiltInBlocks.Thermometer,
            BuiltInBlocks.Hygrometer,
            BuiltInBlocks.Target,
            BuiltInBlocks.Dispenser,
            BuiltInBlocks.Furniture,
            BuiltInBlocks.Piston
        ];

        public override void OnBlockGenerated(int value, int x, int y, int z, bool isLoaded) {
            m_subsystemElectricity.OnElectricElementBlockGenerated(x, y, z);
        }

        public override void OnBlockAdded(int value, int oldValue, int x, int y, int z) {
            m_subsystemElectricity.OnElectricElementBlockAdded(x, y, z);
        }

        public override void OnBlockRemoved(int value, int newValue, int x, int y, int z) {
            m_subsystemElectricity.OnElectricElementBlockRemoved(x, y, z);
        }

        public override void OnBlockModified(int value, int oldValue, int x, int y, int z) {
            m_subsystemElectricity.OnElectricElementBlockModified(x, y, z);
        }

        public override void OnBlockStartMoving(int value, int newValue, int x, int y, int z, MovingBlock movingBlock) {
            m_subsystemElectricity.m_pointsToUpdate[new Point3(x, y, z)] = true;
        }

        public override void OnBlockStopMoving(int value, int oldValue, int x, int y, int z, MovingBlock movingBlock) {
            m_subsystemElectricity.m_pointsToUpdate[new Point3(x, y, z)] = true;
        }

        public override void OnChunkDiscarding(TerrainChunk chunk) {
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