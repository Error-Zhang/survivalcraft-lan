namespace Engine.Voxels.Chunks {
    public readonly record struct VoxelValue {
        const int BlockIdBits = 12;
        const int LightBits = 4;
        const int DataBits = 18;
        public const int LightShift = BlockIdBits;
        public const int DataShift = LightShift + LightBits;
        const int PackedBits = DataShift + DataBits;

        internal const ulong PackedMask = (1UL << PackedBits) - 1;
        internal const ulong PackedLightMask = (ulong)MaximumLight << LightShift;

        public const int MaximumBlockId = (1 << BlockIdBits) - 1;
        public const int MaximumLight = (1 << LightBits) - 1;
        public const int MaximumData = (1 << DataBits) - 1;

        // 方块编号占第 0～11 位，光照占第 12～15 位，状态数据占第 16～33 位。
        // 方块编号 0 表示空气。
        public ulong Packed { get; }

        public int BlockId => (int)(Packed & MaximumBlockId);
        public int Light => (int)((Packed >> LightShift) & MaximumLight);
        public int Data => (int)((Packed >> DataShift) & MaximumData);

        public VoxelValue(int blockId, int light = 0, int data = 0) {
            if (unchecked((uint)blockId) > MaximumBlockId) {
                throw new ArgumentOutOfRangeException(nameof(blockId));
            }
            if (unchecked((uint)light) > MaximumLight) {
                throw new ArgumentOutOfRangeException(nameof(light));
            }
            if (unchecked((uint)data) > MaximumData) {
                throw new ArgumentOutOfRangeException(nameof(data));
            }

            Packed = (uint)blockId | ((ulong)(uint)light << LightShift) | ((ulong)(uint)data << DataShift);
        }

        private VoxelValue(ulong packed) => Packed = packed;

        public static VoxelValue FromPacked(ulong packed) {
            if (packed > PackedMask) {
                throw new ArgumentOutOfRangeException(nameof(packed), "Reserved voxel bits must be zero.");
            }

            return new VoxelValue(packed);
        }
    }
}
