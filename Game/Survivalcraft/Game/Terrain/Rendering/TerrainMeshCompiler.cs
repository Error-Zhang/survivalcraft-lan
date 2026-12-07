using Engine;
using Engine.Graphics;

namespace Game;

// 每个渲染器持有自己的编译器，并在渲染线程上复用暂存空间。
public sealed class TerrainMeshCompiler {
    const int SubsetCount = 7;

    struct SubsetCounts {
        public int Indices;
        public int Vertices;
        public int UploadedIndices;
        public int UploadedVertices;
    }

    sealed class TextureGroup {
        public readonly SubsetCounts[] Subsets = new SubsetCounts[SubsetCount];
        public Texture2D Texture;
        public TerrainColumnGeometry.Buffer Buffer;
        public int IndexCount;
        public int VertexCount;

        public void Clear() {
            Texture = null;
            Buffer = null;
            IndexCount = 0;
            VertexCount = 0;
            Array.Clear(Subsets);
        }
    }

    readonly Dictionary<Texture2D, int> m_textureGroups = [];
    readonly List<TextureGroup> m_groups = [];
    readonly DynamicArray<TerrainColumnGeometry.Buffer> m_uploads = [];
    readonly DynamicArray<int> m_indices32 = [];
    readonly DynamicArray<ushort> m_indices16 = [];
    readonly DynamicArray<TerrainVertex> m_vertices = [];

    public void Replace(ReadOnlySpan<TerrainGeometry> geometries, DynamicArray<TerrainColumnGeometry.Buffer> destination) {
        Compile(geometries, destination, replace: true, translation: null);
    }

    internal void Append(TerrainGeometry geometry, DynamicArray<TerrainColumnGeometry.Buffer> destination, Vector3 translation) {
        Compile([geometry], destination, replace: false, translation);
    }

    void Compile(ReadOnlySpan<TerrainGeometry> geometries, DynamicArray<TerrainColumnGeometry.Buffer> destination,
        bool replace, Vector3? translation) {
        try {
            GroupSubsets(geometries);
            CreateBuffers();
            UploadSubsets(geometries, translation);

            if (replace) {
                // 预留目标容量后，新缓冲区可以一次提交，再也不必执行上传。
                if (destination.Capacity < m_uploads.Count) {
                    destination.Capacity = m_uploads.Count;
                }
                DisposeBuffers(destination);
            }
            destination.AddRange(m_uploads);
            m_uploads.Clear();
        }
        finally {
            int groupCount = m_textureGroups.Count;
            m_textureGroups.Clear();
            for (int index = 0; index < groupCount; index++) {
                m_groups[index].Clear();
            }
            DisposeBuffers(m_uploads);
        }
    }

    void GroupSubsets(ReadOnlySpan<TerrainGeometry> geometries) {
        foreach (TerrainGeometry geometry in geometries) {
            if (geometry?.Draws == null) {
                continue;
            }

            foreach ((Texture2D texture, TerrainGeometry draw) in geometry.Draws) {
                if (draw.Subsets.Length == 0) {
                    continue;
                }
                if (!m_textureGroups.TryGetValue(texture, out int groupIndex)) {
                    groupIndex = m_textureGroups.Count;
                    if (groupIndex == m_groups.Count) {
                        m_groups.Add(new TextureGroup());
                    }
                    m_textureGroups.Add(texture, groupIndex);
                    m_groups[groupIndex].Texture = texture;
                }
                TextureGroup group = m_groups[groupIndex];
                for (int index = 0; index < draw.Subsets.Length; index++) {
                    TerrainGeometrySubset subset = draw.Subsets[index];
                    group.Subsets[index].Indices += subset.Indices.Count;
                    group.Subsets[index].Vertices += subset.Vertices.Count;
                    group.IndexCount += subset.Indices.Count;
                    group.VertexCount += subset.Vertices.Count;
                }
            }
        }
    }

    void CreateBuffers() {
        for (int index = 0; index < m_textureGroups.Count; index++) {
            TextureGroup group = m_groups[index];
            if (group.IndexCount == 0) {
                continue;
            }

            TerrainColumnGeometry.Buffer buffer = new() { Texture = group.Texture };
            m_uploads.Add(buffer);
            buffer.IndexBuffer = new IndexBuffer(IndexBuffer.FormatForVertexCount(group.VertexCount), group.IndexCount);
            buffer.VertexBuffer = new VertexBuffer(TerrainVertex.VertexDeclaration, group.VertexCount);
            group.Buffer = buffer;

            int indexStart = 0;
            int vertexStart = 0;
            for (int subsetIndex = 0; subsetIndex < SubsetCount; subsetIndex++) {
                SubsetCounts subset = group.Subsets[subsetIndex];
                buffer.SubsetIndexBufferStarts[subsetIndex] = indexStart;
                buffer.SubsetVertexBufferStarts[subsetIndex] = vertexStart;
                indexStart += subset.Indices;
                vertexStart += subset.Vertices;
                buffer.SubsetIndexBufferEnds[subsetIndex] = indexStart;
                buffer.SubsetVertexBufferEnds[subsetIndex] = vertexStart;
            }
        }
    }

    void UploadSubsets(ReadOnlySpan<TerrainGeometry> geometries, Vector3? translation) {
        foreach (TerrainGeometry geometry in geometries) {
            if (geometry?.Draws == null) {
                continue;
            }

            foreach ((Texture2D texture, TerrainGeometry draw) in geometry.Draws) {
                if (!m_textureGroups.TryGetValue(texture, out int groupIndex)) {
                    continue;
                }
                TextureGroup group = m_groups[groupIndex];
                TerrainColumnGeometry.Buffer buffer = group.Buffer;
                if (buffer == null) {
                    continue;
                }

                for (int index = 0; index < draw.Subsets.Length; index++) {
                    TerrainGeometrySubset subset = draw.Subsets[index];
                    if (subset.Indices.Count == 0) {
                        continue;
                    }

                    ref SubsetCounts counts = ref group.Subsets[index];
                    int vertexStart = buffer.SubsetVertexBufferStarts[index] + counts.UploadedVertices;
                    int indexStart = buffer.SubsetIndexBufferStarts[index] + counts.UploadedIndices;
                    UploadIndices(buffer.IndexBuffer, subset.Indices, vertexStart, indexStart);
                    UploadVertices(buffer.VertexBuffer, subset.Vertices, vertexStart, translation);
                    counts.UploadedIndices += subset.Indices.Count;
                    counts.UploadedVertices += subset.Vertices.Count;
                }
            }
        }
    }

    void UploadIndices(IndexBuffer buffer, PooledDynamicArray<int> indices, int vertexStart, int indexStart) {
        if (buffer.IndexFormat == IndexFormat.SixteenBits) {
            m_indices16.Count = indices.Count;
            TerrainRenderer.ShiftIndices(indices.Array, m_indices16.Array, vertexStart, indices.Count);
            buffer.SetData(m_indices16.Array, 0, indices.Count, indexStart);
        }
        else {
            m_indices32.Count = indices.Count;
            TerrainRenderer.ShiftIndices(indices.Array, m_indices32.Array, vertexStart, indices.Count);
            buffer.SetData(m_indices32.Array, 0, indices.Count, indexStart);
        }
    }

    void UploadVertices(VertexBuffer buffer, PooledDynamicArray<TerrainVertex> vertices, int vertexStart, Vector3? translation) {
        if (translation is not Vector3 offset) {
            buffer.SetData(vertices.Array, 0, vertices.Count, vertexStart);
            return;
        }

        m_vertices.Count = vertices.Count;
        for (int index = 0; index < vertices.Count; index++) {
            TerrainVertex vertex = vertices[index];
            vertex.X += offset.X;
            vertex.Y += offset.Y;
            vertex.Z += offset.Z;
            m_vertices[index] = vertex;
        }
        buffer.SetData(m_vertices.Array, 0, vertices.Count, vertexStart);
    }

    public static void DisposeBuffers(DynamicArray<TerrainColumnGeometry.Buffer> buffers) {
        foreach (TerrainColumnGeometry.Buffer buffer in buffers) {
            buffer.Dispose();
        }
        buffers.Clear();
    }
}
