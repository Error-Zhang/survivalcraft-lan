namespace Game {
    public class IronHammerBlock : HammerBlock {
        public static int Index = 230;

        public IronHammerBlock() : base(47, 63) { }

        public override int GetPriorityUse(int value, ComponentMiner componentMiner) =>
            componentMiner.Project.FindSubsystem<SubsystemFurnitureBlockBehavior>()?.CanCraftFurnitureWithHammer == true
                ? base.GetPriorityUse(value, componentMiner)
                : 0;
    }
}