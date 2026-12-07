using Engine;
using Engine.Graphics;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [ComponentTemplate("DiggingCracks")]
    public class ComponentDiggingCracks : Component, IDrawable {
        public SubsystemTerrain m_subsystemTerrain;

        public SubsystemSky m_subsystemSky;

        public ComponentMiner m_componentMiner;

        public Texture2D[] m_textures;

        public Shader m_shader;

        readonly record struct CrackMesh(Point3 Position, long Value, Texture2D Texture);

        PooledDynamicArray<TerrainVertex> m_vertices = [];
        PooledDynamicArray<int> m_indices = [];
        PooledDynamicArray<TerrainVertex> m_pendingVertices = [];
        PooledDynamicArray<int> m_pendingIndices = [];
        CrackMesh? m_mesh;

        public static int[] m_drawOrders = [1];

        public int[] DrawOrders => m_drawOrders;

        public virtual void Draw(Camera camera, int drawOrder) {
            if (m_componentMiner.DigCellFace is not CellFace target
                || m_componentMiner.DigProgress <= 0f || m_componentMiner.DigTime <= 0.2f
                || !m_componentMiner.TryReadCurrentDigTarget(target, out long cellValue)) {
                return;
            }

            Block block = m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(cellValue)];
            Texture2D texture = m_subsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture;
            if (!PrepareCrackMesh(target, cellValue, texture, block) || m_indices.Count == 0) {
                return;
            }

            Vector3 viewPosition = camera.InvertedViewMatrix.Translation;
            Vector3 v = new(MathF.Floor(viewPosition.X), 0f, MathF.Floor(viewPosition.Z));
            Matrix value = Matrix.CreateTranslation(v - viewPosition) * camera.ViewMatrix.OrientationMatrix * camera.ProjectionMatrix;
            Display.BlendState = BlendState.NonPremultiplied;
            Display.DepthStencilState = DepthStencilState.Default;
            Display.RasterizerState = RasterizerState.CullCounterClockwiseScissor;
            m_shader.GetParameter("u_origin").SetValue(v.XZ);
            m_shader.GetParameter("u_viewProjectionMatrix").SetValue(value);
            m_shader.GetParameter("u_viewPosition").SetValue(camera.ViewPosition);
            m_shader.GetParameter("u_samplerState").SetValue(SamplerState.PointWrap);
            m_shader.GetParameter("u_fogYMultiplier").SetValue(m_subsystemSky.VisibilityRangeYMultiplier);
            m_shader.GetParameter("u_fogColor").SetValue(new Vector3(m_subsystemSky.ViewFogColor));
            m_shader.GetParameter("u_fogBottomTopDensity")
                .SetValue(new Vector3(m_subsystemSky.ViewFogBottom, m_subsystemSky.ViewFogTop, m_subsystemSky.ViewFogDensity));
            m_shader.GetParameter("u_hazeStartDensity").SetValue(new Vector2(m_subsystemSky.ViewHazeStart, m_subsystemSky.ViewHazeDensity));
            m_shader.GetParameter("u_alphaThreshold").SetValue(0.5f);
            m_shader.GetParameter("u_texture")
                .SetValue(block.GetDiggingCrackingTexture(m_componentMiner, m_componentMiner.m_digProgress, cellValue, m_textures));
            Display.DrawUserIndexed(
                PrimitiveType.TriangleList,
                m_shader,
                TerrainVertex.VertexDeclaration,
                m_vertices.Array,
                0,
                m_vertices.Count,
                m_indices.Array,
                0,
                m_indices.Count
            );
        }

        internal bool PrepareCrackMesh(CellFace target, long value, Texture2D texture, Block block) {
            CrackMesh key = new(target.Point, value, texture);
            if (m_mesh == key) {
                return true;
            }

            m_pendingVertices.Clear();
            m_pendingIndices.Clear();
            using TerrainGeometry geometry = new(texture);
            try {
                block.GenerateTerrainVertices(m_subsystemTerrain.BlockGeometryGenerator, geometry, value, target.X, target.Y, target.Z);
                foreach (TerrainGeometry draw in geometry.Draws.Values) {
                    foreach (TerrainGeometrySubset subset in draw.Subsets) {
                        int vertexBase = m_pendingVertices.Count;
                        foreach (int index in subset.Indices) {
                            m_pendingIndices.Add(index + vertexBase);
                        }
                        foreach (TerrainVertex vertex in subset.Vertices) {
                            TerrainVertex source = subset.UsesBlockAtlas ? BlockTextureAtlas.GetCrackSourceVertex(vertex) : vertex;
                            m_pendingVertices.Add(block.SetDiggingCrackingTextureTransform(source));
                        }
                    }
                }
            }
            finally {
                geometry.ReturnOwnedBuffers();
            }
            // 网格生成包含方块回调，回调期间更换方块后保留旧缓存。
            if (!m_componentMiner.TryReadCurrentDigTarget(target, out long current) || current != value) {
                return false;
            }

            (m_vertices, m_pendingVertices) = (m_pendingVertices, m_vertices);
            (m_indices, m_pendingIndices) = (m_pendingIndices, m_indices);
            m_mesh = key;
            return true;
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemSky = Project.FindSubsystem<SubsystemSky>(true);
            m_componentMiner = Entity.FindComponent<ComponentMiner>(true);
            if (GameRuntimeServices.IsHeadless) {
                return;
            }
            m_shader = ContentManager.Get<Shader>("Shaders/AlphaTested");
            m_textures = new Texture2D[8];
            for (int i = 0; i < 8; i++) {
                m_textures[i] = ContentManager.Get<Texture2D>($"Textures/Cracks{i + 1}");
            }
        }

        public override void Dispose() {
            m_mesh = null;
            m_vertices.Dispose();
            m_indices.Dispose();
            m_pendingVertices.Dispose();
            m_pendingIndices.Dispose();
            m_shader = null;
            m_textures = null;
        }
    }
}
