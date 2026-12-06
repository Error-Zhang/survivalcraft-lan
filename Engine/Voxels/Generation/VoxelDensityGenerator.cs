namespace Engine.Voxels {
    public interface IVoxelDensitySource {
        float SampleDensity(Point3 worldCell, int sampleX, int sampleZ);

        VoxelValue ClassifyCell(Point3 localCell, float density);
    }

    public interface IVoxelSectionSource {
        VoxelValue SampleCell(Point3 localCell);
    }

    public static class VoxelDensityGenerator {
        // 已有每格材料规则的生成器可直接构造分段，并共享空气和同质表示。
        public static VoxelChunk GenerateSection<TSource>(Point3 coordinates, ref TSource source)
            where TSource : struct, IVoxelSectionSource, allows ref struct {
            SectionBuilder builder = default;
            for (int z = 0; z < VoxelChunk.Size; z++) {
                for (int x = 0; x < VoxelChunk.Size; x++) {
                    for (int y = 0; y < VoxelChunk.Size; y++) {
                        builder.Append(source.SampleCell(new Point3(x, y, z)));
                    }
                }
            }
            return builder.Build(coordinates);
        }

        // 邻接区块在边界使用相同的世界采样坐标。区块内插值按 X、Z、Y 计算。
        public static VoxelChunk Generate<TSource>(Point3 coordinates, int horizontalStep, int verticalStep, ref TSource source)
            where TSource : struct, IVoxelDensitySource, allows ref struct {
            ValidateStep(horizontalStep);
            ValidateStep(verticalStep);
            int horizontalSamples = VoxelChunk.Size / horizontalStep + 1;
            int verticalSamples = VoxelChunk.Size / verticalStep + 1;
            Point3 origin = coordinates * VoxelChunk.Size;
            Span<float> samples = stackalloc float[horizontalSamples * horizontalSamples * verticalSamples];
            int sample = 0;
            for (int z = 0; z < horizontalSamples; z++) {
                for (int x = 0; x < horizontalSamples; x++) {
                    for (int y = 0; y < verticalSamples; y++) {
                        Point3 worldCell = new(origin.X + x * horizontalStep, origin.Y + y * verticalStep, origin.Z + z * horizontalStep);
                        samples[sample++] = source.SampleDensity(worldCell, x, z);
                    }
                }
            }

            SectionBuilder builder = default;
            for (int z = 0; z < VoxelChunk.Size; z++) {
                for (int x = 0; x < VoxelChunk.Size; x++) {
                    int sampleX = x / horizontalStep;
                    int sampleZ = z / horizontalStep;
                    float fractionX = (float)(x % horizontalStep) / horizontalStep;
                    float fractionZ = (float)(z % horizontalStep) / horizontalStep;
                    int start = (sampleZ * horizontalSamples + sampleX) * verticalSamples;
                    int rowStride = horizontalSamples * verticalSamples;
                    float bottom = InterpolateLayer(samples, start, verticalSamples, rowStride, fractionX, fractionZ);
                    for (int layer = 0; layer < verticalSamples - 1; layer++) {
                        float top = InterpolateLayer(samples, start + layer + 1, verticalSamples, rowStride, fractionX, fractionZ);
                        int startY = layer * verticalStep;
                        for (int offset = 0; offset < verticalStep; offset++) {
                            float density = MathUtils.Lerp(bottom, top, (float)offset / verticalStep);
                            builder.Append(source.ClassifyCell(new Point3(x, startY + offset, z), density));
                        }
                        bottom = top;
                    }
                }
            }

            return builder.Build(coordinates);
        }

        struct SectionBuilder {
            VoxelValue[] m_cells;
            VoxelValue m_firstValue;
            int m_count;

            public void Append(VoxelValue value) {
                if (m_count == 0) {
                    m_firstValue = value;
                }
                if (m_cells == null && value != m_firstValue) {
                    m_cells = new VoxelValue[VoxelChunk.CellCount];
                    if (m_firstValue != default) {
                        m_cells.AsSpan(0, m_count).Fill(m_firstValue);
                    }
                }
                if (m_cells != null) {
                    m_cells[m_count] = value;
                }
                m_count++;
            }

            public readonly VoxelChunk Build(Point3 coordinates) => m_cells != null
                ? VoxelChunk.FromDenseStorage(coordinates, m_cells)
                : m_firstValue != default ? new VoxelChunk(coordinates, m_firstValue) : null;
        }

        static float InterpolateLayer(ReadOnlySpan<float> samples, int index, int columnStride, int rowStride, float x, float z) {
            float near = MathUtils.Lerp(samples[index], samples[index + columnStride], x);
            float far = MathUtils.Lerp(samples[index + rowStride], samples[index + rowStride + columnStride], x);
            return MathUtils.Lerp(near, far, z);
        }

        static void ValidateStep(int step) {
            if (step <= 0 || VoxelChunk.Size % step != 0) {
                throw new ArgumentOutOfRangeException(nameof(step), "采样间隔必须整除区块边长。");
            }
        }
    }
}
