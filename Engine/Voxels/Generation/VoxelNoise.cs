namespace Engine.Voxels.Generation {
    public static class VoxelNoise {
        const uint LatticeStepX = 0x9E3779B1u;
        const uint LatticeStepY = 0x85EBCA77u;
        const uint LatticeStepZ = 0xC2B2AE3Du;

        // 间距以世界单元计，采样范围为 0 到 1。
        public static double Sample2D(int seed, int x, int z, int spacing) {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(spacing);
            double weightX = SplitCoordinate(x, spacing, out int latticeX);
            double weightZ = SplitCoordinate(z, spacing, out int latticeZ);
            uint corner = unchecked((uint)latticeX * LatticeStepX + (uint)latticeZ * LatticeStepZ);
            return SamplePlane(unchecked((uint)seed), corner, weightX, weightZ);
        }

        public static double Sample3D(int seed, int x, int y, int z, int spacing) {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(spacing);
            double weightX = SplitCoordinate(x, spacing, out int latticeX);
            double weightY = SplitCoordinate(y, spacing, out int latticeY);
            double weightZ = SplitCoordinate(z, spacing, out int latticeZ);
            uint corner = unchecked((uint)latticeX * LatticeStepX + (uint)latticeY * LatticeStepY + (uint)latticeZ * LatticeStepZ);
            uint seedBits = unchecked((uint)seed);
            double lower = SamplePlane(seedBits, corner, weightX, weightZ);
            double upper = SamplePlane(seedBits, unchecked(corner + LatticeStepY), weightX, weightZ);
            return MathUtils.Lerp(lower, upper, weightY);
        }

        static double SplitCoordinate(int coordinate, int spacing, out int latticeCoordinate) {
            latticeCoordinate = Math.DivRem(coordinate, spacing, out int remainder);
            // 负坐标向下取整，确保格点内的插值权重连续。
            if (remainder < 0) {
                latticeCoordinate--;
                remainder += spacing;
            }
            double fraction = (double)remainder / spacing;
            return fraction * fraction * (3.0 - 2.0 * fraction);
        }

        static double SamplePlane(uint seed, uint corner, double weightX, double weightZ) {
            double near = SampleRow(seed, corner, weightX);
            double far = SampleRow(seed, unchecked(corner + LatticeStepZ), weightX);
            return MathUtils.Lerp(near, far, weightZ);
        }

        static double SampleRow(uint seed, uint corner, double weightX) {
            double left = SampleLattice(seed, corner);
            double right = SampleLattice(seed, unchecked(corner + LatticeStepX));
            return MathUtils.Lerp(left, right, weightX);
        }

        static double SampleLattice(uint seed, uint key) => MathUtils.Hash(key ^ seed) * (1.0 / uint.MaxValue);
    }
}
