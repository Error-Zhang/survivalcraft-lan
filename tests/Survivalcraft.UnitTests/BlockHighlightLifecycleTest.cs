using System.Reflection;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Graphics;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class BlockHighlightLifecycleTest {
    const int BlockId = VoxelValue.MaximumBlockId;
    static readonly Point3 s_cell = new(5, TerrainColumn.SliceHeight, 7);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectionAndEditHintRequireTheResidentBlockThatTheRayHit(bool client) {
        using Fixture fixture = new(client);
        long original = Terrain.MakeBlockValue(BlockId, 4, VoxelValue.MaximumData);
        fixture.Terrain.SetCellValueFast(s_cell, original);
        TerrainRaycastResult hit = fixture.SetHit(original);

        fixture.SetResidency(1);
        Assert.Null(fixture.Highlight.NearbyEditableCell);
        Assert.False(fixture.Highlight.TryGetTerrainHit(out _, out _));
        Assert.False(fixture.Highlight.TryReadDigTarget(hit.CellFace, out _));

        fixture.SetResidency(3);
        long relit = Terrain.ReplaceLight(original, 14);
        fixture.Terrain.SetCellValueFast(s_cell, relit);
        Assert.Equal(s_cell, fixture.Highlight.NearbyEditableCell);
        Assert.True(fixture.Highlight.TryGetTerrainHit(out _, out long selected));
        Assert.Equal(relit, selected);

        fixture.Terrain.SetCellValueFast(s_cell, Terrain.ReplaceData(relit, VoxelValue.MaximumData - 1));
        Assert.Null(fixture.Highlight.NearbyEditableCell);
        Assert.False(fixture.Highlight.TryGetTerrainHit(out _, out _));
        Assert.False(fixture.Highlight.TryReadDigTarget(hit.CellFace, out _));
    }

    [Fact]
    public void FailingGeometryBuildReleasesItsBuffersAndKeepsTheCommittedCache() {
        using Fixture fixture = new(client: false);
        long original = Terrain.MakeBlockValue(BlockId, 4, 1);
        fixture.Terrain.SetCellValueFast(s_cell, original);
        TerrainRaycastResult hit = fixture.SetHit(original);
        ComponentBlockHighlight.Geometry first = fixture.Highlight.GetOrBuildGeometry(hit, original, fixture.Texture);
        PooledDynamicArray<TerrainVertex> firstVertices = first.SubsetOpaque.Vertices;
        Assert.True(firstVertices.Capacity > 0);

        long relit = Terrain.ReplaceLight(original, 12);
        fixture.Terrain.SetCellValueFast(s_cell, relit);
        fixture.Block.FailBuild = true;
        Assert.Throws<InvalidOperationException>(() => fixture.Highlight.GetOrBuildGeometry(hit, relit, fixture.Texture));
        Assert.Equal(0, fixture.Block.LastVertices.Capacity);
        Assert.Equal(0, fixture.Block.LastIndices.Capacity);
        Assert.Equal(0, fixture.Block.ExtraVertices.Capacity);
        Assert.True(firstVertices.Capacity > 0);

        fixture.Terrain.SetCellValueFast(s_cell, original);
        Assert.Same(first, fixture.Highlight.GetOrBuildGeometry(hit, original, fixture.Texture));

        fixture.Block.FailBuild = false;
        fixture.Terrain.SetCellValueFast(s_cell, relit);
        Assert.NotSame(first, fixture.Highlight.GetOrBuildGeometry(hit, relit, fixture.Texture));
        Assert.Equal(0, firstVertices.Capacity);
    }

    [Fact]
    public void DisposalUnregistersTheShaderAndReturnsTheGeometryBuffers() {
        using Fixture fixture = new(client: false);
        Shader shader = new();
        typeof(ComponentBlockHighlight).GetField("m_shader", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(fixture.Highlight, shader);
        long value = Terrain.MakeBlockValue(BlockId, 4, 1);
        fixture.Terrain.SetCellValueFast(s_cell, value);
        TerrainRaycastResult hit = fixture.SetHit(value);
        fixture.Highlight.GetOrBuildGeometry(hit, value, fixture.Texture);

        fixture.Highlight.Dispose();
        fixture.Highlight.Dispose();

        Assert.True(shader.m_isDisposed);
        Assert.DoesNotContain(shader, GraphicsResource.m_resources);
        Assert.Equal(0, fixture.Block.LastVertices.Capacity);
        Assert.Equal(0, fixture.Block.LastIndices.Capacity);
        Assert.Equal(0, fixture.Block.ExtraVertices.Capacity);
        Assert.Null(fixture.Highlight.NearbyEditableCell);
    }

    sealed class Fixture : IDisposable {
        readonly Func<bool> m_previousClient = NetworkManager.IsClientRunningFunc;
        readonly BlockRegistryFixture m_registry;
        readonly TerrainUpdater m_updater;
        readonly TerrainColumn m_column;
        readonly bool m_client;

        public Fixture(bool client) {
            m_client = client;
            m_registry = BlockRegistryFixture.Install((BuiltInBlocks.Air, new AirBlock()), (BlockId, Block));
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            SubsystemTerrain terrain = new() { m_project = project, Terrain = Terrain };
            terrain.BindDependencies();
            m_updater = new TerrainUpdater(terrain);
            terrain.TerrainUpdater = m_updater;
            Highlight = new ComponentBlockHighlight { m_subsystemTerrain = terrain };
            m_column = Terrain.AllocateColumn(0, 0);
            m_column.UsesLocalSectionStreaming = true;
            SetResidency(3);
            NetworkManager.IsClientRunningFunc = () => client;
        }

        public Terrain Terrain { get; } = new();
        public ProbeBlock Block { get; } = new();
        public ComponentBlockHighlight Highlight { get; }
        public Texture2D Texture { get; } = CreateTexture();

        public void SetResidency(uint sections) {
            m_column.ResidentSectionMask = m_client ? 3u : sections;
            m_column.NetworkSectionMask = m_client ? sections : 3u;
        }

        public TerrainRaycastResult SetHit(long value) {
            TerrainRaycastResult hit = new() { CellFace = new CellFace(s_cell, 1), Value = value, Distance = 1f };
            Highlight.m_highlightRaycastResult = hit;
            return hit;
        }

        public void Dispose() {
            Highlight.Dispose();
            m_updater.Dispose();
            Terrain.Dispose();
            m_registry.Dispose();
            NetworkManager.IsClientRunningFunc = m_previousClient;
        }
    }

    sealed class ProbeBlock : CubeBlock {
        readonly Texture2D m_extraTexture = CreateTexture();
        public bool FailBuild { get; set; }
        public PooledDynamicArray<TerrainVertex> LastVertices { get; private set; }
        public PooledDynamicArray<int> LastIndices { get; private set; }
        public PooledDynamicArray<TerrainVertex> ExtraVertices { get; private set; }

        public override bool IsEditable_(long value) => true;

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            LastVertices = geometry.SubsetOpaque.Vertices;
            LastIndices = geometry.SubsetOpaque.Indices;
            ExtraVertices = geometry.GetGeometry(m_extraTexture).SubsetOpaque.Vertices;
            LastVertices.Add(default);
            LastIndices.Add(0);
            ExtraVertices.Add(default);
            if (FailBuild) {
                throw new InvalidOperationException("模拟选框网格构建失败。");
            }
        }
    }

    static Texture2D CreateTexture() => (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
}