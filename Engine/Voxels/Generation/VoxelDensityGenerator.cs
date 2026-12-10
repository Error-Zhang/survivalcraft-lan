namespace Engine.Voxels.Generation {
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
                            float density = InterpolateVertical(bottom, top, offset, verticalStep);
                            builder.Append(source.ClassifyCell(new Point3(x, startY + offset, z), density));
                        }
                        bottom = top;
                    }
                }
            }

            return builder.Build(coordinates);
        }

        // 采样面按 Y、Z、X 排列。输出每条竖列的负密度位，Y 从区块底部起算。
        public static void CopyNegativeDensityFace(ReadOnlySpan<float> samples, int horizontalStep, int verticalStep, int face,
            int height, Span<ushort> destination) {
            ValidateStep(horizontalStep);
            ValidateStep(verticalStep);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)face), 4u, nameof(face));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(unchecked((uint)height), (uint)VoxelChunk.Size, nameof(height));
            ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, VoxelChunk.Size, nameof(destination));
            int horizontalSamples = VoxelChunk.Size / horizontalStep + 1;
            int verticalStride = horizontalSamples * horizontalSamples;
            int verticalSamples = VoxelChunk.Size / verticalStep + 1;
            ArgumentOutOfRangeException.ThrowIfLessThan(samples.Length, verticalStride * verticalSamples, nameof(samples));

            Point3 normal = VoxelFace.GetOffset(face);
            int edge = normal.X > 0 || normal.Z > 0 ? VoxelChunk.Size - 1 : 0;
            for (int shaft = 0; shaft < VoxelChunk.Size; shaft++) {
                int x = normal.X != 0 ? edge : shaft;
                int z = normal.Z != 0 ? edge : shaft;
                int start = z / horizontalStep * horizontalSamples + x / horizontalStep;
                float fractionX = (float)(x % horizontalStep) / horizontalStep;
                float fractionZ = (float)(z % horizontalStep) / horizontalStep;
                float bottom = InterpolateLayer(samples, start, 1, horizontalSamples, fractionX, fractionZ);
                uint mask = 0;
                for (int bottomY = 0; bottomY < height; bottomY += verticalStep) {
                    start += verticalStride;
                    float top = InterpolateLayer(samples, start, 1, horizontalSamples, fractionX, fractionZ);
                    int count = Math.Min(verticalStep, height - bottomY);
                    for (int offset = 0; offset < count; offset++) {
                        if (InterpolateVertical(bottom, top, offset, verticalStep) < 0f) {
                            mask |= 1u << (bottomY + offset);
                        }
                    }
                    bottom = top;
                }
                destination[shaft] = (ushort)mask;
            }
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

        static float InterpolateVertical(float bottom, float top, int offset, int verticalStep) =>
            MathUtils.Lerp(bottom, top, (float)offset / verticalStep);

        static void ValidateStep(int step) {
            if (step <= 0 || VoxelChunk.Size % step != 0) {
                throw new ArgumentOutOfRangeException(nameof(step), "采样间隔必须整除区块边长。");
            }
        }
    }
}
