using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainShaftHeightTest {
    const int SolidBlockId = 1;
    const int LocalX = 3;
    const int LocalZ = 5;

    [Fact]
    public void TopWaitsForParkedIntermediateSectionWhenThePreviousTopIsAir() {
        using LightingFixture fixture = new();
        TerrainColumn column = fixture.Column;
        column.SetTopHeightFast(LocalX, LocalZ, 65);
        column.ResidentSectionMask = (1u << 1) | (1u << 4);
        column.SetCellValueFast(LocalX, 20, LocalZ, SolidBlockId);
        VoxelChunk buried = new(new Point3(column.Coords.X, 2, column.Coords.Y));
        buried.SetCell(LocalX, 8, LocalZ, new VoxelValue(SolidBlockId));
        VoxelSectionArchive archive = new(column.Coords, 0, TerrainColumn.SlicesCount);
        archive.Park(2, buried, new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight]);
        column.ParkedSections = archive;

        fixture.Recalculate();

        Assert.Equal(65, column.GetTopHeightFast(LocalX, LocalZ));
        Assert.Null(column.GetStoredVoxelChunk(2));

        Assert.True(archive.TryRestore(2, out VoxelChunk restored));
        column.WriteGeneratedSection(restored);
        archive.Release(2);
        column.ResidentSectionMask |= (1u << 2) | (1u << 3);
        fixture.Recalculate();

        Assert.Equal(40, column.GetTopHeightFast(LocalX, LocalZ));
        Assert.Null(column.GetStoredVoxelChunk(3));
        Assert.Null(column.GetStoredVoxelChunk(4));
    }

    [Fact]
    public void TopMovesDownToParkedBlocksOutsideTheEntireResidentWindow() {
        using LightingFixture fixture = new();
        TerrainColumn column = fixture.Column;
        column.SetTopHeightFast(LocalX, LocalZ, 241);
        column.ResidentSectionMask = 0b111111u << 10;
        VoxelSectionArchive archive = new(column.Coords, 0, TerrainColumn.SlicesCount);
        byte[] scratch = new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];
        VoxelChunk buried = new(new Point3(column.Coords.X, 2, column.Coords.Y));
        buried.SetCell(LocalX, 8, LocalZ, new VoxelValue(SolidBlockId));
        const int unknownSection = 4;
        for (int section = 0; section < 10; section++) {
            if (section != unknownSection) {
                archive.Park(section, section == 2 ? buried : null, scratch);
            }
        }
        column.ParkedSections = archive;

        fixture.Recalculate();
        Assert.Equal(241, column.GetTopHeightFast(LocalX, LocalZ));

        archive.Park(unknownSection, null, scratch);
        fixture.Recalculate();

        Assert.Equal(40, column.GetTopHeightFast(LocalX, LocalZ));
        Assert.Equal(0b111111u << 10, column.ResidentSectionMask);
        Assert.Null(column.GetStoredVoxelChunk(2));
        Assert.True(archive.TryRestore(2, out VoxelChunk restored));
        Assert.Equal(new VoxelValue(SolidBlockId), restored.GetCell(LocalX, 8, LocalZ));
    }

    [Fact]
    public void EmptyShaftResetsOnlyAfterTheColumnBottomIsConfirmed() {
        using LightingFixture fixture = new();
        TerrainColumn column = fixture.Column;
        column.SetTopHeightFast(LocalX, LocalZ, 65);
        column.SetTemperatureFast(LocalX, LocalZ, 7);
        column.ResidentSectionMask = 0b11110;

        fixture.Recalculate();
        Assert.Equal(65, column.GetTopHeightFast(LocalX, LocalZ));

        column.ResidentSectionMask |= 1;
        fixture.Recalculate();

        Assert.Equal(0, column.GetTopHeightFast(LocalX, LocalZ));
        Assert.Equal(7, column.GetTemperatureFast(LocalX, LocalZ));
        Assert.Null(column.GetStoredVoxelChunk(0));
    }

    [Fact]
    public void ResidentBlockAboveThePreviousTopRaisesItAcrossAGap() {
        using LightingFixture fixture = new();
        TerrainColumn column = fixture.Column;
        column.SetTopHeightFast(LocalX, LocalZ, 20);
        column.ResidentSectionMask = 1u << 4;
        column.SetCellValueFast(LocalX, 65, LocalZ, SolidBlockId);

        fixture.Recalculate();

        Assert.Equal(65, column.GetTopHeightFast(LocalX, LocalZ));
    }

    sealed class LightingFixture : IDisposable {
        readonly BlockRegistryFixture m_registry = BlockRegistryFixture.Install(
            (BuiltInBlocks.Air, new AirBlock()),
            (SolidBlockId, new CubeBlock()));
        readonly Terrain m_terrain = new();
        readonly TerrainUpdater m_updater;

        public LightingFixture() {
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            SubsystemTerrain subsystem = new() { m_project = project, Terrain = m_terrain };
            subsystem.BindDependencies();
            m_updater = new TerrainUpdater(subsystem);
            Column = m_terrain.AllocateColumn(-1, -2);
            Column.UsesLocalSectionStreaming = true;
        }

        public TerrainColumn Column { get; }

        public void Recalculate() => m_updater.GenerateChunkSunLightAndHeight(Column, 0);

        public void Dispose() {
            m_updater.Dispose();
            m_terrain.Dispose();
            m_registry.Dispose();
        }
    }
}
