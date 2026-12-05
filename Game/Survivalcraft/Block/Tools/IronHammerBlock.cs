namespace Game {
    [BlockId("iron_hammer")]
    public class IronHammerBlock : HammerBlock {
        public override int GetPriorityUse(int value, ComponentMiner componentMiner) =>
            componentMiner.Project.FindSubsystem<SubsystemFurnitureBlockBehavior>()?.CanCraftFurnitureWithHammer == true
                ? base.GetPriorityUse(value, componentMiner)
                : 0;
    }
}