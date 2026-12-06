using Engine;
using Engine.Graphics;
using Engine.Media;
using System.Runtime.CompilerServices;

namespace Game {
    public static class BlockRenderer {
        public struct ImageExtrusionKey {
            public Image Image;

            public int Slot;

            public override int GetHashCode() => Image.GetHashCode() ^ Slot.GetHashCode();

            public override bool Equals(object obj) {
                if (obj != null) {
                    ImageExtrusionKey imageExtrusionKey = (ImageExtrusionKey)obj;
                    if (imageExtrusionKey.Image == Image) {
                        return imageExtrusionKey.Slot == Slot;
                    }
                }
                return false;
            }
        }

        public static DrawBlockEnvironmentData m_defaultEnvironmentData = new();

        public static Vector4[] m_slotTexCoords = [];

        public static Dictionary<ImageExtrusionKey, BlockMesh> m_imageExtrusionsCache = [];

        public static bool DrawImageExtrusionEnabled = true;

        static BlockRenderer() {
            BlockRegistry.RegistryChanged += ClearWorldCaches;
            GameManager.ProjectDisposed += _ => ClearWorldCaches();
        }

        internal static void Initialize() {
            using Stream layout = ContentManager.GetStream(BlocksTexturesManager.DefaultAtlasAsset + ".json")
                ?? throw new InvalidDataException("Missing generated block atlas layout.");
            BlockTextureAtlas.Load(layout);
            CalculateSlotTexCoordTables();
        }

        static void ClearWorldCaches() {
            m_imageExtrusionsCache.Clear();
        }

        public static void DrawCubeBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Vector3 size,
            ref Matrix matrix,
            Color color,
            Color topColor,
            DrawBlockEnvironmentData environmentData) {
            DrawCubeBlock(
                primitivesRenderer,
                value,
                size,
                1f,
                ref matrix,
                color,
                topColor,
                environmentData,
                environmentData.SubsystemTerrain != null
                    ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                    : BlocksTexturesManager.DefaultBlocksTexture
            );
        }

        // 绘制与预扩容使用同一批次键，确保预留容量能被实际批次使用。
        public static TexturedBatch3D GetTexturedBatch(PrimitivesRenderer3D primitivesRenderer, Texture2D texture, TexturedBatchKey batchKey) =>
            primitivesRenderer.TexturedBatch(
                texture,
                batchKey.UseAlphaTest,
                batchKey.Layer,
                batchKey.DepthStencilState,
                batchKey.RasterizerState,
                batchKey.BlendState,
                batchKey.SamplerState
            );

        static readonly ConditionalWeakTable<BlockRegistrySnapshot, Dictionary<long, BlockDrawDemand>> m_blockDrawDemandCache = new();

        static BlockRegistrySnapshot GetRegistry(DrawBlockEnvironmentData environmentData) =>
            GetRegistry(environmentData?.SubsystemTerrain);

        static BlockRegistrySnapshot GetRegistry(SubsystemTerrain terrain) =>
            (terrain == null ? GameRuntimeServices.Application : terrain.RuntimeServices).BlockRegistry;

        public static BlockDrawDemand GetBlockDrawDemand(long value, SubsystemTerrain subsystemTerrain) {
            BlockRegistrySnapshot registry = GetRegistry(subsystemTerrain);
            Dictionary<long, BlockDrawDemand> cache = m_blockDrawDemandCache.GetOrCreateValue(registry);
            if (!cache.TryGetValue(value, out BlockDrawDemand demand)) {
                Block block = registry.Blocks[Terrain.ExtractContents(value)];
                demand = block?.GetDrawDemand(value, subsystemTerrain);
                cache[value] = demand;
            }
            return demand;
        }

        public static void DrawCubeBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Vector3 size,
            float height,
            ref Matrix matrix,
            Color color,
            Color topColor,
            DrawBlockEnvironmentData environmentData) {
            DrawCubeBlock(
                primitivesRenderer,
                value,
                size,
                height,
                ref matrix,
                color,
                topColor,
                environmentData,
                environmentData.SubsystemTerrain != null
                    ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                    : BlocksTexturesManager.DefaultBlocksTexture
            );
        }

        public static void DrawCubeBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Vector3 size,
            float height,
            ref Matrix matrix,
            Color color,
            Color topColor,
            DrawBlockEnvironmentData environmentData,
            Texture2D texture) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            TexturedBatch3D texturedBatch3D = GetTexturedBatch(primitivesRenderer, texture, TexturedBatchKey.Cube);
            float s = LightingManager.LightIntensityByLightValue[environmentData.Light];
            color = Color.MultiplyColorOnlyNotSaturated(color, s);
            topColor = Color.MultiplyColorOnlyNotSaturated(topColor, s);
            Vector3 translation = matrix.Translation;
            Vector3 vector = matrix.Right * size.X;
            Vector3 v = matrix.Up * size.Y * height;
            Vector3 v2 = matrix.Forward * size.Z;
            Vector3 v3 = translation + 0.5f * (-vector - v - v2);
            Vector3 v4 = translation + 0.5f * (vector - v - v2);
            Vector3 v5 = translation + 0.5f * (-vector + v - v2);
            Vector3 v6 = translation + 0.5f * (vector + v - v2);
            Vector3 v7 = translation + 0.5f * (-vector - v + v2);
            Vector3 v8 = translation + 0.5f * (vector - v + v2);
            Vector3 v9 = translation + 0.5f * (-vector + v + v2);
            Vector3 v10 = translation + 0.5f * (vector + v + v2);
            if (environmentData.ViewProjectionMatrix.HasValue) {
                Matrix m = environmentData.ViewProjectionMatrix.Value;
                Vector3.Transform(ref v3, ref m, out v3);
                Vector3.Transform(ref v4, ref m, out v4);
                Vector3.Transform(ref v5, ref m, out v5);
                Vector3.Transform(ref v6, ref m, out v6);
                Vector3.Transform(ref v7, ref m, out v7);
                Vector3.Transform(ref v8, ref m, out v8);
                Vector3.Transform(ref v9, ref m, out v9);
                Vector3.Transform(ref v10, ref m, out v10);
            }
            int num = Terrain.ExtractContents(value);
            Block block = GetRegistry(environmentData).Blocks[num];
            Vector4 vector2;
            int textureSlotCount = BlockTextureAtlas.UsesAtlas(texture) ? 0 : block.GetTextureSlotCount(value);
            int textureSlot = block.GetFaceTextureSlot(0, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            vector2.W = MathUtils.Lerp(vector2.Y, vector2.W, height);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnlyNotSaturated(color, LightingManager.CalculateLighting(-matrix.Forward)),
                p1: v3,
                p2: v5,
                p3: v6,
                p4: v4,
                texCoord1: new Vector2(vector2.X, vector2.W),
                texCoord2: new Vector2(vector2.X, vector2.Y),
                texCoord3: new Vector2(vector2.Z, vector2.Y),
                texCoord4: new Vector2(vector2.Z, vector2.W)
            );
            textureSlot = block.GetFaceTextureSlot(2, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            vector2.W = MathUtils.Lerp(vector2.Y, vector2.W, height);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnlyNotSaturated(color, LightingManager.CalculateLighting(matrix.Forward)),
                p1: v7,
                p2: v8,
                p3: v10,
                p4: v9,
                texCoord1: new Vector2(vector2.Z, vector2.W),
                texCoord2: new Vector2(vector2.X, vector2.W),
                texCoord3: new Vector2(vector2.X, vector2.Y),
                texCoord4: new Vector2(vector2.Z, vector2.Y)
            );
            textureSlot = block.GetFaceTextureSlot(5, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnlyNotSaturated(color, LightingManager.CalculateLighting(-matrix.Up)),
                p1: v3,
                p2: v4,
                p3: v8,
                p4: v7,
                texCoord1: new Vector2(vector2.X, vector2.Y),
                texCoord2: new Vector2(vector2.Z, vector2.Y),
                texCoord3: new Vector2(vector2.Z, vector2.W),
                texCoord4: new Vector2(vector2.X, vector2.W)
            );
            textureSlot = block.GetFaceTextureSlot(4, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnlyNotSaturated(topColor, LightingManager.CalculateLighting(matrix.Up)),
                p1: v5,
                p2: v9,
                p3: v10,
                p4: v6,
                texCoord1: new Vector2(vector2.X, vector2.W),
                texCoord2: new Vector2(vector2.X, vector2.Y),
                texCoord3: new Vector2(vector2.Z, vector2.Y),
                texCoord4: new Vector2(vector2.Z, vector2.W)
            );
            textureSlot = block.GetFaceTextureSlot(1, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            vector2.W = MathUtils.Lerp(vector2.Y, vector2.W, height);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnlyNotSaturated(color, LightingManager.CalculateLighting(-matrix.Right)),
                p1: v3,
                p2: v7,
                p3: v9,
                p4: v5,
                texCoord1: new Vector2(vector2.Z, vector2.W),
                texCoord2: new Vector2(vector2.X, vector2.W),
                texCoord3: new Vector2(vector2.X, vector2.Y),
                texCoord4: new Vector2(vector2.Z, vector2.Y)
            );
            textureSlot = block.GetFaceTextureSlot(3, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            vector2.W = MathUtils.Lerp(vector2.Y, vector2.W, height);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnly(color, LightingManager.CalculateLighting(matrix.Right)),
                p1: v4,
                p2: v6,
                p3: v10,
                p4: v8,
                texCoord1: new Vector2(vector2.X, vector2.W),
                texCoord2: new Vector2(vector2.X, vector2.Y),
                texCoord3: new Vector2(vector2.Z, vector2.Y),
                texCoord4: new Vector2(vector2.Z, vector2.W)
            );
        }

        public static void DrawCubeBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Vector3 size,
            ref Matrix matrix,
            Color color,
            Color topColor,
            DrawBlockEnvironmentData environmentData,
            Texture2D texture) {
            DrawCubeBlock(
                primitivesRenderer,
                value,
                size,
                1f,
                ref matrix,
                color,
                topColor,
                environmentData,
                texture
            );
        }

        public static void DrawFlatOrImageExtrusionBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            float size,
            ref Matrix matrix,
            Texture2D texture,
            Color color,
            bool isEmissive,
            DrawBlockEnvironmentData environmentData) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            if (DrawImageExtrusionEnabled
                && texture == null
                && !isEmissive
                && (environmentData.DrawBlockMode == DrawBlockMode.FirstPerson || environmentData.DrawBlockMode == DrawBlockMode.ThirdPerson)) {
                DrawImageExtrusionBlock(primitivesRenderer, value, size, ref matrix, color, environmentData);
            }
            else {
                DrawFlatBlock(
                    primitivesRenderer,
                    value,
                    size,
                    ref matrix,
                    texture,
                    color,
                    isEmissive,
                    environmentData
                );
            }
        }

        public static void DrawFlatBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            float size,
            ref Matrix matrix,
            Texture2D texture,
            Color color,
            bool isEmissive,
            DrawBlockEnvironmentData environmentData) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            int num = Terrain.ExtractContents(value);
            Block block = GetRegistry(environmentData).Blocks[num];
            Vector4 vector;
            texture ??= environmentData.SubsystemTerrain != null
                ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                : BlocksTexturesManager.DefaultBlocksTexture;
            int textureSlotCount = block.GetTextureSlotCount(value);
            int textureSlot = block.GetFaceTextureSlot(-1, value);
            vector = BlockTextureAtlas.UsesAtlas(texture)
                ? m_slotTexCoords[textureSlot]
                : BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            if (!isEmissive) {
                float s = LightingManager.LightIntensityByLightValue[environmentData.Light];
                color = Color.MultiplyColorOnly(color, s);
            }
            Vector3 translation = matrix.Translation;
            Vector3 vector2;
            Vector3 vector3;
            if (environmentData.BillboardDirection.HasValue) {
                vector2 = Vector3.Normalize(Vector3.Cross(environmentData.BillboardDirection.Value, Vector3.UnitY));
                vector3 = -Vector3.Normalize(Vector3.Cross(environmentData.BillboardDirection.Value, vector2));
            }
            else {
                vector2 = matrix.Right;
                vector3 = matrix.Up;
            }
            Vector3 v = translation + 0.85f * size * (-vector2 - vector3);
            Vector3 v2 = translation + 0.85f * size * (vector2 - vector3);
            Vector3 v3 = translation + 0.85f * size * (-vector2 + vector3);
            Vector3 v4 = translation + 0.85f * size * (vector2 + vector3);
            if (environmentData.ViewProjectionMatrix.HasValue) {
                Matrix m = environmentData.ViewProjectionMatrix.Value;
                Vector3.Transform(ref v, ref m, out v);
                Vector3.Transform(ref v2, ref m, out v2);
                Vector3.Transform(ref v3, ref m, out v3);
                Vector3.Transform(ref v4, ref m, out v4);
            }
            TexturedBatch3D texturedBatch3D = GetTexturedBatch(primitivesRenderer, texture, TexturedBatchKey.Flat);
            texturedBatch3D.QueueQuad(
                v,
                v3,
                v4,
                v2,
                new Vector2(vector.X, vector.W),
                new Vector2(vector.X, vector.Y),
                new Vector2(vector.Z, vector.Y),
                new Vector2(vector.Z, vector.W),
                color
            );
            if (!environmentData.BillboardDirection.HasValue) {
                texturedBatch3D.QueueQuad(
                    v,
                    v2,
                    v4,
                    v3,
                    new Vector2(vector.X, vector.W),
                    new Vector2(vector.Z, vector.W),
                    new Vector2(vector.Z, vector.Y),
                    new Vector2(vector.X, vector.Y),
                    color
                );
            }
        }

        public static void DrawImageExtrusionBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            float size,
            ref Matrix matrix,
            Color color,
            DrawBlockEnvironmentData environmentData) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            int num = Terrain.ExtractContents(value);
            Block block = GetRegistry(environmentData).Blocks[num];
            try {
                Image image = environmentData.SubsystemTerrain != null
                    ? (Image)environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture.Tag
                    : (Image)BlocksTexturesManager.DefaultBlocksTexture.Tag;
                BlockMesh imageExtrusionBlockMesh = GetImageExtrusionBlockMesh(image, block.GetFaceTextureSlot(-1, value));
                DrawMeshBlock(primitivesRenderer, imageExtrusionBlockMesh, color, 1.7f * size, ref matrix, environmentData);
            }
            catch (Exception) {
                // ignored
            }
        }

        public static BlockMesh GetImageExtrusionBlockMesh(Image image, int slot) {
            ImageExtrusionKey imageExtrusionKey = default;
            imageExtrusionKey.Image = image;
            imageExtrusionKey.Slot = slot;
            if (!m_imageExtrusionsCache.TryGetValue(imageExtrusionKey, out BlockMesh value)) {
                value = new BlockMesh { UsesAtlasCoordinates = true };
                int num = (int)MathF.Round(m_slotTexCoords[slot].X * image.Width);
                int num2 = (int)MathF.Round(m_slotTexCoords[slot].Y * image.Height);
                int num3 = (int)MathF.Round(m_slotTexCoords[slot].Z * image.Width);
                int num4 = (int)MathF.Round(m_slotTexCoords[slot].W * image.Height);
                int num5 = MathUtils.Max(num3 - num, num4 - num2);
                value.AppendImageExtrusion(
                    image,
                    new Rectangle(num, num2, num3 - num, num4 - num2),
                    new Vector3(1f / num5, 1f / num5, 0.0833333358f),
                    Color.White,
                    0
                );
                m_imageExtrusionsCache.Add(imageExtrusionKey, value);
            }
            return value;
        }

        public static void DrawMeshBlock(PrimitivesRenderer3D primitivesRenderer,
            BlockMesh blockMesh,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            Texture2D texture = environmentData.SubsystemTerrain != null
                ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                : BlocksTexturesManager.DefaultBlocksTexture;
            DrawMeshBlock(
                primitivesRenderer,
                blockMesh,
                texture,
                Color.White,
                size,
                ref matrix,
                environmentData
            );
        }

        public static void DrawMeshBlock(PrimitivesRenderer3D primitivesRenderer,
            BlockMesh blockMesh,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            Texture2D texture = environmentData.SubsystemTerrain != null
                ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                : BlocksTexturesManager.DefaultBlocksTexture;
            DrawMeshBlock(
                primitivesRenderer,
                blockMesh,
                texture,
                color,
                size,
                ref matrix,
                environmentData
            );
        }

        public static void DrawMeshBlock(PrimitivesRenderer3D primitivesRenderer,
            BlockMesh blockMesh,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData,
            GeometrySubsetType subsetType) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            Texture2D texture = environmentData.SubsystemTerrain != null
                ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                : BlocksTexturesManager.DefaultBlocksTexture;
            DrawMeshBlock(
                primitivesRenderer,
                blockMesh,
                texture,
                color,
                size,
                ref matrix,
                environmentData,
                subsetType
            );
        }

        public static void DrawMeshBlock(PrimitivesRenderer3D primitivesRenderer,
            BlockMesh blockMesh,
            Texture2D texture,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            DrawMeshBlock(
                primitivesRenderer,
                blockMesh,
                texture,
                color,
                size,
                ref matrix,
                environmentData,
                GeometrySubsetType.AlphaTest
            );
        }

        public static void DrawMeshBlock(PrimitivesRenderer3D primitivesRenderer,
            BlockMesh blockMesh,
            Texture2D texture,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData,
            GeometrySubsetType subsetType) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            float num = LightingManager.LightIntensityByLightValue[environmentData.Light];
            Vector4 vector = new(color);
            Vector4 vector2 = new(new Vector3(vector.X, vector.Y, vector.Z) * num, vector.W);
            // 半透明网格只读深度，让前后表面继续参与混合。
            TexturedBatchKey batchKey = subsetType == GeometrySubsetType.Transparent
                ? TexturedBatchKey.MeshTransparent
                : TexturedBatchKey.MeshAlphaTest;
            TexturedBatch3D texturedBatch3D = GetTexturedBatch(primitivesRenderer, texture, batchKey);
            bool flag = false;
            Matrix m = !environmentData.ViewProjectionMatrix.HasValue ? matrix : matrix * environmentData.ViewProjectionMatrix.Value;
            if (size != 1f) {
                m = Matrix.CreateScale(size) * m;
            }
            if (m.M14 != 0f
                || m.M24 != 0f
                || m.M34 != 0f
                || m.M44 != 1f) {
                flag = true;
            }
            if (BlockTextureAtlas.UsesAtlas(texture)) {
                blockMesh = BlockTextureAtlas.GetPackedMesh(blockMesh);
            }
            int count = blockMesh.Vertices.Count;
            BlockMeshVertex[] array = blockMesh.Vertices.Array;
            int count2 = blockMesh.Indices.Count;
            int[] array2 = blockMesh.Indices.Array;
            DynamicArray<VertexPositionColorTexture> triangleVertices = texturedBatch3D.TriangleVertices;
            int count3 = triangleVertices.Count;
            int count4 = triangleVertices.Count;
            triangleVertices.Count += count;
            for (int i = 0; i < count; i++) {
                BlockMeshVertex blockMeshVertex = array[i];
                if (flag) {
                    Vector4 v2 = new(blockMeshVertex.Position, 1f);
                    Vector4.Transform(ref v2, ref m, out v2);
                    float num2 = 1f / v2.W;
                    blockMeshVertex.Position = new Vector3(v2.X * num2, v2.Y * num2, v2.Z * num2);
                }
                else {
                    Vector3.Transform(ref blockMeshVertex.Position, ref m, out blockMeshVertex.Position);
                }
                Color color2 = !blockMeshVertex.IsEmissive
                    ? new Color(
                        (byte)(blockMeshVertex.Color.R * vector2.X),
                        (byte)(blockMeshVertex.Color.G * vector2.Y),
                        (byte)(blockMeshVertex.Color.B * vector2.Z),
                        (byte)(blockMeshVertex.Color.A * vector2.W)
                    )
                    : new Color(
                        (byte)(blockMeshVertex.Color.R * vector.X),
                        (byte)(blockMeshVertex.Color.G * vector.Y),
                        (byte)(blockMeshVertex.Color.B * vector.Z),
                        (byte)(blockMeshVertex.Color.A * vector.W)
                    );
                triangleVertices.Array[count4++] = new VertexPositionColorTexture(
                    blockMeshVertex.Position,
                    color2,
                    blockMeshVertex.TextureCoordinates
                );
            }
            DynamicArray<int> triangleIndices = texturedBatch3D.TriangleIndices;
            int count5 = triangleIndices.Count;
            triangleIndices.Count += count2;
            for (int j = 0; j < count2; j++) {
                triangleIndices.Array[count5++] = count3 + array2[j];
            }
        }

        public static void CalculateSlotTexCoordTables() {
            Vector4[] coordinates = new Vector4[BlockTextureAtlas.SlotCount];
            for (int i = 0; i < coordinates.Length; i++) {
                coordinates[i] = TextureSlotToTextureCoords(i);
            }
            m_slotTexCoords = coordinates;
        }

        public static Vector4 TextureSlotToTextureCoords(int slot) {
            Vector4 bounds = BlockTextureAtlas.GetBounds(slot);
            float insetX = (bounds.Z - bounds.X) * 0.001f;
            float insetY = (bounds.W - bounds.Y) * 0.001f;
            return new Vector4(bounds.X + insetX, bounds.Y + insetY, bounds.Z - insetX, bounds.W - insetY);
        }

        public static Vector4[] GetslotTexCoords(int textureSlotCount) {
            int totalCount = textureSlotCount * textureSlotCount;
            Vector4[] slotTexCoords = new Vector4[totalCount];
            for (int i = 0; i < totalCount; i++) {
                int num = i % textureSlotCount;
                int num2 = i / textureSlotCount;
                float x = (num + 0.001f) / textureSlotCount;
                float y = (num2 + 0.001f) / textureSlotCount;
                float z = (num + 1 - 0.001f) / textureSlotCount;
                float w = (num2 + 1 - 0.001f) / textureSlotCount;
                slotTexCoords[i] = new Vector4(x, y, z, w);
            }
            return slotTexCoords;
        }

    }
}
