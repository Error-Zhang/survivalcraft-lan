using Engine;
using Engine.Graphics;

namespace Game {
    public sealed class TerrainColumnGeometry : IDisposable {
        internal readonly TerrainGeometry[] Sections = new TerrainGeometry[TerrainColumn.SlicesCount];
        internal readonly DynamicArray<Buffer> Buffers = [];
        internal readonly int[] ContentsHashes = new int[TerrainColumn.SlicesCount];
        internal readonly int[] GeneratedContentsHashes = new int[TerrainColumn.SlicesCount];
        internal readonly float[] HazeEnds = new float[4];
        internal volatile bool HasNewMesh;

        internal void InvalidateSection(int section) => GeneratedContentsHashes[section] = 0;

        internal void InvalidateContents() => Array.Clear(GeneratedContentsHashes);

        internal void DisposeBuffers() {
            foreach (Buffer buffer in Buffers) {
                buffer.Dispose();
            }
            Buffers.Clear();
        }

        internal void RemoveSections(uint mask) {
            lock (this) {
                for (int section = 0; section < Sections.Length; section++) {
                    if ((mask & (1u << section)) != 0) {
                        Utilities.Dispose(ref Sections[section]);
                        ContentsHashes[section] = 0;
                        InvalidateSection(section);
                    }
                }
                HasNewMesh = true;
            }
        }

        public void Dispose() {
            DisposeBuffers();
            for (int section = 0; section < Sections.Length; section++) {
                Utilities.Dispose(ref Sections[section]);
            }
        }

        public class Buffer : IDisposable {
            public VertexBuffer VertexBuffer;

            public IndexBuffer IndexBuffer;

            public Texture2D Texture;

            public int[] SubsetIndexBufferStarts = new int[7];

            public int[] SubsetIndexBufferEnds = new int[7];

            public int[] SubsetVertexBufferStarts = new int[7];

            public int[] SubsetVertexBufferEnds = new int[7];

            public virtual void Dispose() {
                Utilities.Dispose(ref VertexBuffer);
                Utilities.Dispose(ref IndexBuffer);
            }
        }
    }
}
