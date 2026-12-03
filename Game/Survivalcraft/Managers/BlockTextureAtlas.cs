using System.Runtime.CompilerServices;
using System.Text.Json;
using Engine;
using Engine.Graphics;

namespace Game {
    public static class BlockTextureAtlas {
        static Dictionary<string, int> m_slotsByName = new(StringComparer.Ordinal);
        static Point2[] m_cells = [];
        static Vector4[] m_bounds = [];
        static Dictionary<int, int[]> m_animationsByAnchor = [];
        static readonly ConditionalWeakTable<BlockMesh, BlockMesh> m_packedMeshes = new();
        static readonly ConditionalWeakTable<Texture2D, object> m_atlasTextures = new();
        static readonly object m_textureMarker = new();

        public static int SlotCount => m_cells.Length;

        public static int Columns { get; private set; }
        public static int Rows { get; private set; }
        public static int TileSize { get; private set; }

        public static void Load(Stream stream) {
            ArgumentNullException.ThrowIfNull(stream);
            using JsonDocument document = JsonDocument.Parse(stream);
            JsonElement root = document.RootElement;
            int columns = root.GetProperty("Columns").GetInt32();
            int rows = root.GetProperty("Rows").GetInt32();
            int tileSize = root.GetProperty("TileSize").GetInt32();
            if (columns is < 1 or > 256 || rows is < 1 or > 256 || tileSize != 32) {
                throw new InvalidDataException("Invalid block atlas dimensions.");
            }
            int[] slots = root.GetProperty("Slots").EnumerateArray().Select(value => value.GetInt32()).ToArray();
            if (slots.Length < 256 || slots.Any(cell => cell < 0 || cell >= columns * rows)) {
                throw new InvalidDataException("Invalid block atlas slot mapping.");
            }
            Dictionary<string, int> names = new(StringComparer.Ordinal);
            foreach (JsonProperty item in root.GetProperty("Names").EnumerateObject()) {
                int slot = item.Value.GetInt32();
                if ((uint)slot >= slots.Length || !names.TryAdd(item.Name, slot)) {
                    throw new InvalidDataException($"Invalid block texture ID '{item.Name}'.");
                }
            }
            Dictionary<int, int[]> animations = [];
            JsonElement regions = root.GetProperty("Animations");
            foreach (string name in new[] { "Magma", "Water", "Fire" }) {
                int width = name == "Fire" ? 1 : 3;
                int[][] frames = regions.GetProperty(name).EnumerateArray()
                    .Select(row => row.EnumerateArray().Select(value => value.GetInt32()).ToArray()).ToArray();
                if (frames.Length != 3 || frames.Any(row => row.Length != width || row.Any(slot => (uint)slot >= slots.Length))) {
                    throw new InvalidDataException($"Invalid block atlas animation '{name}'.");
                }
                int anchor = width == 1 ? frames[0][0] : frames[1][1];
                animations.Add(anchor, frames.SelectMany(row => row).ToArray());
            }
            m_cells = slots.Select(cell => new Point2(cell % columns, cell / columns)).ToArray();
            m_bounds = m_cells.Select(cell => new Vector4(
                (float)cell.X / columns,
                (float)cell.Y / rows,
                (float)(cell.X + 1) / columns,
                (float)(cell.Y + 1) / rows
            )).ToArray();
            m_slotsByName = names;
            m_animationsByAnchor = animations;
            Columns = columns;
            Rows = rows;
            TileSize = tileSize;
            m_packedMeshes.Clear();
        }

        public static int GetSlot(string textureId) => m_slotsByName.TryGetValue(textureId, out int slot)
            ? slot
            : throw new KeyNotFoundException($"Unknown block texture '{textureId}'.");

        public static Point2 GetCell(int slot) => m_cells[slot];

        internal static int[] GetAnimationFrames(int anchor, int count) =>
            m_animationsByAnchor.TryGetValue(anchor, out int[] frames) && frames.Length == count ? frames : null;

        public static Vector4 GetBounds(int slot) => m_bounds[slot];

        public static Vector4 GetBounds(int slot, int customSlotCount) {
            if (customSlotCount == 0) {
                return GetBounds(slot);
            }
            int x = slot % customSlotCount;
            int y = slot / customSlotCount;
            return new Vector4(
                (float)x / customSlotCount,
                (float)y / customSlotCount,
                (float)(x + 1) / customSlotCount,
                (float)(y + 1) / customSlotCount
            );
        }

        public static Vector2 GetCoordinates(int slot, Vector2 position) {
            Vector4 bounds = GetBounds(slot);
            return new Vector2(MathUtils.Lerp(bounds.X, bounds.Z, position.X), MathUtils.Lerp(bounds.Y, bounds.W, position.Y));
        }

        internal static Vector2 GetModelTileOrigin(int slot) => new((slot & 15) / 16f, (slot >> 4 & 15) / 16f);

        internal static TerrainVertex GetCrackSourceVertex(TerrainVertex vertex) {
            float u = vertex.Tx * (Columns / 32767f);
            float v = vertex.Ty * (Rows / 32767f);
            // Feed tile-local UVs through the existing crack texture transform.
            vertex.Tx = (short)((u - MathF.Floor(u)) * (32767f / 16f));
            vertex.Ty = (short)((v - MathF.Floor(v)) * (32767f / 16f));
            return vertex;
        }

        internal static void RegisterTexture(Texture2D texture) => m_atlasTextures.TryAdd(texture, m_textureMarker);

        internal static bool UsesAtlas(Texture2D texture) => texture != null && m_atlasTextures.TryGetValue(texture, out _);

        internal static BlockMesh GetPackedMesh(BlockMesh mesh) =>
            mesh.UsesAtlasCoordinates ? mesh : m_packedMeshes.GetValue(mesh, PackMesh);

        internal static void InvalidateMesh(BlockMesh mesh) => m_packedMeshes.Remove(mesh);

        static BlockMesh PackMesh(BlockMesh source) {
            // Models supply UVs in the source grid. Split triangles at tile boundaries so
            // interpolated UVs and mesh sides survive when neighboring tiles move apart.
            const int sourceColumns = 16;
            const float tileBoundaryEpsilon = 0.00001f;
            BlockMesh result = new() { UsesAtlasCoordinates = true };
            if (source.Sides != null) {
                result.Sides = [];
            }
            Dictionary<(Vector3, Vector2, Color, byte, bool), int> vertices = new();
            Span<BlockMeshVertex> triangle = stackalloc BlockMeshVertex[3];
            Span<BlockMeshVertex> polygon = stackalloc BlockMeshVertex[8];
            Span<BlockMeshVertex> scratch = stackalloc BlockMeshVertex[8];
            Span<int> polygonIndices = stackalloc int[8];
            for (int index = 0; index < source.Indices.Count; index += 3) {
                for (int corner = 0; corner < 3; corner++) {
                    triangle[corner] = source.Vertices.Array[source.Indices.Array[index + corner]];
                    triangle[corner].TextureCoordinates *= sourceColumns;
                }
                Vector2 a = triangle[0].TextureCoordinates;
                Vector2 b = triangle[1].TextureCoordinates;
                Vector2 c = triangle[2].TextureCoordinates;
                int binding = triangle[0].TextureBinding;
                Vector2 origin = GetModelTileOrigin(binding - 1) * sourceColumns;
                if (binding > 0 && triangle[1].TextureBinding == binding && triangle[2].TextureBinding == binding
                    && (binding > 256 || (InsideTile(a, origin) && InsideTile(b, origin) && InsideTile(c, origin)))) {
                    for (int i = 0; i < 3; i++) {
                        triangle[i].TextureCoordinates -= origin;
                        polygonIndices[i] = AddVertex(triangle[i], binding - 1, result, vertices);
                        result.Indices.Add(polygonIndices[i]);
                    }
                    result.Sides?.Add(source.Sides.Array[index / 3]);
                    continue;
                }
                int left = (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X)) + tileBoundaryEpsilon);
                int top = (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) + tileBoundaryEpsilon);
                int right = (int)MathF.Floor(MathF.Max(a.X, MathF.Max(b.X, c.X)) - tileBoundaryEpsilon);
                int bottom = (int)MathF.Floor(MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) - tileBoundaryEpsilon);
                for (int y = top; y <= Math.Max(top, bottom); y++) {
                    for (int x = left; x <= Math.Max(left, right); x++) {
                        triangle.CopyTo(polygon);
                        int count = 3;
                        if (left < right || top < bottom) {
                            count = Clip(polygon[..count], scratch, x, true, true);
                            count = Clip(scratch[..count], polygon, x + 1, true, false);
                            count = Clip(polygon[..count], scratch, y, false, true);
                            count = Clip(scratch[..count], polygon, y + 1, false, false);
                        }
                        if (count < 3) {
                            continue;
                        }
                        int slot = (x & 15) + (y & 15) * sourceColumns;
                        for (int i = 0; i < count; i++) {
                            BlockMeshVertex vertex = polygon[i];
                            vertex.TextureCoordinates -= new Vector2(x, y);
                            polygonIndices[i] = AddVertex(vertex, slot, result, vertices);
                        }
                        for (int i = 1; i < count - 1; i++) {
                            result.Indices.Add(polygonIndices[0]);
                            result.Indices.Add(polygonIndices[i]);
                            result.Indices.Add(polygonIndices[i + 1]);
                            result.Sides?.Add(source.Sides.Array[index / 3]);
                        }
                    }
                }
            }
            return result;
        }

        static bool InsideTile(Vector2 uv, Vector2 origin) =>
            uv.X >= origin.X && uv.X <= origin.X + 1f && uv.Y >= origin.Y && uv.Y <= origin.Y + 1f;

        static int AddVertex(BlockMeshVertex vertex, int slot, BlockMesh mesh,
            Dictionary<(Vector3, Vector2, Color, byte, bool), int> vertices) {
            Vector2 uv = vertex.TextureCoordinates;
            vertex.TextureCoordinates = GetCoordinates(slot, new Vector2(
                Math.Clamp(uv.X, 0.001f, 0.999f), Math.Clamp(uv.Y, 0.001f, 0.999f)
            ));
            var key = (vertex.Position, vertex.TextureCoordinates, vertex.Color, vertex.Face, vertex.IsEmissive);
            if (!vertices.TryGetValue(key, out int index)) {
                index = mesh.Vertices.Count;
                vertices.Add(key, index);
                mesh.Vertices.Add(vertex);
            }
            return index;
        }

        static int Clip(ReadOnlySpan<BlockMeshVertex> input, Span<BlockMeshVertex> output, float edge, bool horizontal, bool keepGreater) {
            int count = 0;
            if (input.IsEmpty) {
                return count;
            }
            BlockMeshVertex previous = input[^1];
            float previousDistance = (horizontal ? previous.TextureCoordinates.X : previous.TextureCoordinates.Y) - edge;
            foreach (BlockMeshVertex current in input) {
                float distance = (horizontal ? current.TextureCoordinates.X : current.TextureCoordinates.Y) - edge;
                bool previousInside = keepGreater ? previousDistance >= 0 : previousDistance <= 0;
                bool inside = keepGreater ? distance >= 0 : distance <= 0;
                if (previousInside != inside) {
                    float amount = previousDistance / (previousDistance - distance);
                    output[count++] = new BlockMeshVertex {
                        Position = Vector3.Lerp(previous.Position, current.Position, amount),
                        TextureCoordinates = Vector2.Lerp(previous.TextureCoordinates, current.TextureCoordinates, amount),
                        Color = Color.Lerp(previous.Color, current.Color, amount),
                        Face = current.Face,
                        IsEmissive = current.IsEmissive
                    };
                }
                if (inside) {
                    output[count++] = current;
                }
                previous = current;
                previousDistance = distance;
            }
            return count;
        }
    }
}
