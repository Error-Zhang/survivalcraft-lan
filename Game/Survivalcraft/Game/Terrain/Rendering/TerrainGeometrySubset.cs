using Engine;

namespace Game {
    public class TerrainGeometrySubset : IDisposable {
        public PooledDynamicArray<TerrainVertex> Vertices = [];

        public PooledDynamicArray<int> Indices = [];

        internal bool UsesBlockAtlas;

        public object m_tag;

        public object Tag {
            get => m_tag;
            set => m_tag = value;
        }

        public TerrainGeometrySubset() { }

        public TerrainGeometrySubset(PooledDynamicArray<TerrainVertex> vertices, PooledDynamicArray<int> indices) {
            Vertices = vertices;
            Indices = indices;
        }

        public void Dispose() {
            Vertices.Clear();
            Indices.Clear();
        }
    }
}
