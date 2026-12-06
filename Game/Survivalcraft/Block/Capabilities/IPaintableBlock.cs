namespace Game {
    public interface IPaintableBlock {
        static IPaintableBlock Find(Block block) => block as IPaintableBlock ?? (block as CubeBlock)?.Painting;

        int? GetPaintColor(long value);

        long Paint(SubsystemTerrain subsystemTerrain, long value, int? color);
    }
}
