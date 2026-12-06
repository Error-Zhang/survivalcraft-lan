namespace Game {
    public interface IElectricWireElementBlock : IElectricElementBlock {
        int GetConnectedWireFacesMask(long value, int face);
    }
}