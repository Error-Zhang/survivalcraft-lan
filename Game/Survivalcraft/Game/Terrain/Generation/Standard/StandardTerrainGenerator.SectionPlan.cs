using Engine.Voxels;

namespace Game;

public partial class StandardTerrainGenerator {
    internal readonly record struct SectionMaterialBounds(float MinimumSandstone, float MaximumSandstone, float MinimumBasalt, float MaximumBasalt) {
        public static SectionMaterialBounds Measure(ReadOnlySpan<SurfaceMaterials> materials) {
            float minimumSandstone = float.PositiveInfinity;
            float maximumSandstone = float.NegativeInfinity;
            float minimumBasalt = float.PositiveInfinity;
            float maximumBasalt = float.NegativeInfinity;
            foreach (ref readonly SurfaceMaterials material in materials) {
                minimumSandstone = MathF.Min(minimumSandstone, material.SandstoneDepth);
                maximumSandstone = MathF.Max(maximumSandstone, material.SandstoneDepth);
                minimumBasalt = MathF.Min(minimumBasalt, material.BasaltDepth);
                maximumBasalt = MathF.Max(maximumBasalt, material.BasaltDepth);
            }
            return new SectionMaterialBounds(minimumSandstone, maximumSandstone, minimumBasalt, maximumBasalt);
        }
    }

    bool TryClassifyUniformSection(int bottomY, int oceanLevel, ReadOnlySpan<float> densityPlanes, SectionMaterialBounds materials,
        out VoxelValue value) {
        const float maximumSampleMagnitude = 4096f;
        float minimum = float.PositiveInfinity;
        float maximum = float.NegativeInfinity;
        foreach (float sample in densityPlanes) {
            if (!(MathF.Abs(sample) <= maximumSampleMagnitude)) {
                value = default;
                return false;
            }
            minimum = MathF.Min(minimum, sample);
            maximum = MathF.Max(maximum, sample);
        }

        // 精确插值在采样的最小值和最大值之间。此范围内三次浮点插值的累计舍入误差小于 1/64。
        const float roundingAllowance = 1f / 64f;
        minimum -= roundingAllowance;
        maximum += roundingAllowance;
        if (maximum < 0f) {
            if (bottomY > oceanLevel) {
                value = default;
                return true;
            }
            if (bottomY + VoxelChunk.Size - 1 <= oceanLevel) {
                value = new VoxelValue(BlockIds.Water);
                return true;
            }
        }
        else if (minimum >= 0f) {
            if (maximum < materials.MinimumSandstone) {
                value = new VoxelValue(BlockIds.Sandstone);
                return true;
            }
            if (minimum >= materials.MaximumSandstone) {
                if (maximum < materials.MinimumBasalt) {
                    value = new VoxelValue(BlockIds.Granite);
                    return true;
                }
                if (minimum >= materials.MaximumBasalt) {
                    value = new VoxelValue(BlockIds.Basalt);
                    return true;
                }
            }
        }

        value = default;
        return false;
    }
}
