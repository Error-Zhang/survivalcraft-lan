using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class VrTeleportTerrainTest {
    static readonly Vector3 s_bodySize = new(0.5f, 1.77f, 0.5f);

    [Fact]
    public void ArcStopsAtTheMissingSectionEvenIfThereIsSolidTerrainBelowIt() {
        using Fixture fixture = new();
        TerrainColumn column = fixture.AddColumn(0, 0, 0b101);
        column.SetCellValueFast(5, 15, 5, 1);
        Vector3 origin = new(5.5f, 34f, 5.5f);
        List<Vector3> points = [];

        Assert.Null(ComponentInput.TraceTeleportArc(fixture.Subsystem, origin, -Vector3.UnitY, true, points));
        Assert.NotEmpty(points);
        Assert.True(points[^1].Y >= 32f);

        column.ResidentSectionMask = 0b111;
        TerrainRaycastResult hit = Assert.IsType<TerrainRaycastResult>(
            ComponentInput.TraceTeleportArc(fixture.Subsystem, origin, -Vector3.UnitY, true, points));
        Assert.Equal(new Point3(5, 15, 5), hit.CellFace.Point);
        Assert.Equal(4, hit.CellFace.Face);
        Assert.Equal(16f, points[^1].Y);
    }

    [Fact]
    public void LandingRequiresAllBodySectionsAndUsesKnownHeadroomToChooseCrouching() {
        using Fixture fixture = new();
        fixture.AddColumn(0, 0, 0b11);
        TerrainColumn neighbor = fixture.AddColumn(1, 0, 0b01);
        Vector3 target = new(15.9f, 15f, 8.5f);

        Assert.False(ComponentInput.TryGetTeleportStance(fixture.Subsystem, target, s_bodySize, out _));

        neighbor.ResidentSectionMask = 0b11;
        Assert.True(ComponentInput.TryGetTeleportStance(fixture.Subsystem, target, s_bodySize, out bool forceCrouch));
        Assert.False(forceCrouch);

        neighbor.SetCellValueFast(0, 16, 8, 1);
        Assert.True(ComponentInput.TryGetTeleportStance(fixture.Subsystem, target, s_bodySize, out forceCrouch));
        Assert.True(forceCrouch);

        neighbor.SetCellValueFast(0, 15, 8, 1);
        Assert.False(ComponentInput.TryGetTeleportStance(fixture.Subsystem, target, s_bodySize, out _));
    }

    [Fact]
    public void LargeSignedCoordinatesKeepBothSidesOfTheFootprint() {
        using Fixture fixture = new();
        const int seam = -1_000_000_000;
        int chunkX = seam >> TerrainColumn.SizeBits;
        fixture.AddColumn(chunkX, 0, 1);
        Vector3 target = new(seam, 8f, 8.5f);

        Assert.False(ComponentInput.TryGetTeleportStance(fixture.Subsystem, target, s_bodySize, out _));
        fixture.AddColumn(chunkX - 1, 0, 1);
        Assert.True(ComponentInput.TryGetTeleportStance(fixture.Subsystem, target, s_bodySize, out bool forceCrouch));
        Assert.False(forceCrouch);

        target.X = int.MinValue;
        Assert.False(ComponentInput.TryGetTeleportStance(fixture.Subsystem, target, s_bodySize, out _));
        Assert.Null(ComponentInput.TraceTeleportArc(fixture.Subsystem, new Vector3(2147483648f, 8f, 8f), Vector3.UnitX, true, []));
    }

    [Fact]
    public void ReservedTopCellAllowsOnlyACrouchedLandingBelowIt() {
        using Fixture fixture = new();
        TerrainColumn column = fixture.AddColumn(0, 0, 1u << 15);
        Vector3 target = new(4.5f, 254f, 4.5f);
        column.SetCellValueFast(4, 254, 4, 2);

        Assert.True(ComponentInput.TryGetTeleportStance(fixture.Subsystem, target, s_bodySize, out bool forceCrouch));
        Assert.True(forceCrouch);
        target.Y = 255f;
        Assert.False(ComponentInput.TryGetTeleportStance(fixture.Subsystem, target, s_bodySize, out _));
    }

    [Fact]
    public void ReleaseRechecksTheSupportAndUsesNewHeadroom() {
        using Fixture fixture = new();
        TerrainColumn column = fixture.AddColumn(0, 0, 0b11);
        column.SetCellValueFast(4, 15, 4, 1);
        List<Vector3> points = [];
        TerrainRaycastResult hit = Assert.IsType<TerrainRaycastResult>(ComponentInput.TraceTeleportArc(
            fixture.Subsystem, new Vector3(4.5f, 19f, 4.5f), -Vector3.UnitY, false, points));
        Vector3 target = new(4.5f, 16f, 4.5f);

        column.SetCellValueFast(4, 15, 4, Terrain.MakeBlockValue(1, 12, 0));
        Assert.True(ComponentInput.TryConfirmTeleportLanding(fixture.Subsystem, hit, target, s_bodySize, out bool crouch));
        Assert.False(crouch);

        column.SetCellValueFast(4, 17, 4, 1);
        Assert.True(ComponentInput.TryConfirmTeleportLanding(fixture.Subsystem, hit, target, s_bodySize, out crouch));
        Assert.True(crouch);

        column.ResidentSectionMask = 0b10;
        Assert.False(ComponentInput.TryConfirmTeleportLanding(fixture.Subsystem, hit, target, s_bodySize, out _));
    }

    sealed class Fixture : IDisposable {
        readonly Terrain m_terrain = new();
        readonly BlockRegistryFixture m_registry = BlockRegistryFixture.Install((0, new TestAir()), (1, new TestSolid()), (2, new LadderBlock("Test", 0f)));

        public Fixture() {
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            Subsystem = new SubsystemTerrain { m_project = project, Terrain = m_terrain };
            Subsystem.BindDependencies();
            Subsystem.TerrainUpdater = new TerrainUpdater(Subsystem);
        }

        public SubsystemTerrain Subsystem { get; }

        public TerrainColumn AddColumn(int x, int z, uint resident) {
            TerrainColumn column = m_terrain.AllocateColumn(x, z);
            column.UsesLocalSectionStreaming = true;
            column.ResidentSectionMask = resident;
            return column;
        }

        public void Dispose() {
            Subsystem.TerrainUpdater.Dispose();
            m_terrain.Dispose();
            m_registry.Dispose();
        }
    }

    sealed class TestAir : AirBlock {
        public override bool IsCollidable_(long value) => false;
    }

    sealed class TestSolid : CubeBlock {
        public override bool IsCollidable_(long value) => true;
    }
}
