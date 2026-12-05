namespace Game {
    public interface IPaintableBlock {
        static IPaintableBlock Find(Block block) => block as IPaintableBlock ?? (block as CubeBlock)?.Painting;

        int? GetPaintColor(int value);

        int Paint(SubsystemTerrain subsystemTerrain, int value, int? color);
    }
}
