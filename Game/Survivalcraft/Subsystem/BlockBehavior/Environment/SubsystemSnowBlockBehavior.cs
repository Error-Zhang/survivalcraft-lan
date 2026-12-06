namespace Game {
    [SubsystemTemplate("SnowBlockBehavior")]
    public class SubsystemSnowBlockBehavior : SubsystemBlockBehavior {
        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) {
            if (!CanSupportSnow(Registry, SubsystemTerrain.Terrain.GetCellValue(x, y - 1, z))) {
                SubsystemTerrain.DestroyCell(
                    0,
                    x,
                    y,
                    z,
                    0,
                    false,
                    false
                );
            }
        }

        public static bool CanSupportSnow(BlockRegistrySnapshot registry, long value) {
            Block block = registry.Blocks[Terrain.ExtractContents(value)];
            if (block.IsNonAttachable(value)) {
                return block is LeavesBlock;
            }
            return true;
        }

        public static bool CanBeReplacedBySnow(BlockRegistrySnapshot registry, long value) =>
            registry.Blocks[Terrain.ExtractContents(value)] is FallenLeavesBlock;
    }
}
