using Engine;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("HammerBlockBehavior")]
    public class SubsystemHammerBlockBehavior : SubsystemBlockBehavior {
        public SubsystemFurnitureBlockBehavior m_subsystemFurnitureBlockBehavior;

        public override bool CanUse(ComponentMiner componentMiner) => m_subsystemFurnitureBlockBehavior.CanCraftFurnitureWithHammer;

        public override bool OnUse(Ray3 ray, ComponentMiner componentMiner) {
            if (!CanUse(componentMiner)) {
                return false;
            }
            if (NetworkManager.IsServerRunning
                && componentMiner.ComponentPlayer?.PlayerData.IsMainPlayer != true) {
                return true;
            }
            TerrainRaycastResult? terrainRaycastResult = componentMiner.Raycast<TerrainRaycastResult>(ray, RaycastMode.Digging);
            if (terrainRaycastResult.HasValue) {
                m_subsystemFurnitureBlockBehavior.ScanDesign(terrainRaycastResult.Value.CellFace, ray.Direction, componentMiner);
                return true;
            }
            return false;
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemFurnitureBlockBehavior = Project.FindSubsystem<SubsystemFurnitureBlockBehavior>(true);
        }
    }
}
