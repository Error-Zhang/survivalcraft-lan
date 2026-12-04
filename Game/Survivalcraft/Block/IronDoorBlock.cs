namespace Game {
    [BlockId("iron_door")]
    public class IronDoorBlock : DoorBlock {
        public static int Index = 57;

        public IronDoorBlock() : base("Models/IronDoor", 0.0625f) { }
    }
}