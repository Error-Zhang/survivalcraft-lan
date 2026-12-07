using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainPersistenceLifecycleTest {
    [Fact]
    public void DisposingBeforeTerrainLoadCanBeRepeated() {
        SubsystemTerrain subsystem = new();
        subsystem.Dispose();
        subsystem.Dispose();
    }

    [Fact]
    public void RendererFailureStillDisposesTheStoreAndTerrainAfterTheUpdater() {
        List<string> released = [];
        InvalidOperationException failure = new("Renderer disposal failed.");
        SubsystemTerrain subsystem = CreateSubsystem(new TrackingTerrain(released));
        subsystem.TerrainUpdater = new TrackingUpdater(subsystem, released);
        subsystem.TerrainRenderer = new ThrowingRenderer(released, failure);
        subsystem.TerrainSerializer = new TerrainStore(new RegionFiles(() => new TrackingStream(released)));
        subsystem.TerrainSerializer.SaveSection(Point3.Zero, null);

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(subsystem.Dispose));
        Assert.Equal(["updater", "renderer", "store", "terrain"], released);

        subsystem.Dispose();
        Assert.Equal(4, released.Count);
    }

    [Fact]
    public void FailedSaveReleasesTheUpdateEventAndRemovesTheTemporaryLocation() {
        IOException failure = new("Terrain write failed.");
        using SubsystemTerrain subsystem = CreateSubsystem(new Terrain());
        SubsystemPlayers players = new() { GlobalSpawnPosition = new Vector3(8f, 24f, 8f) };
        subsystem.Project.RegisterSubsystem(players);
        TrackingUpdater updater = new(subsystem, []);
        subsystem.TerrainUpdater = updater;
        subsystem.TerrainSerializer = new TerrainStore(new RegionFiles(() => throw failure));
        TerrainColumn column = subsystem.Terrain.AllocateColumn(0, 0);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = 1;
        column.DirtySectionMask = 1;
        column.SetCellValueFast(0, 0, 0, 1);

        Assert.Same(failure, Assert.Throws<IOException>(() => subsystem.Save(new ValuesDictionary())));
        Assert.Equal(players.GlobalSpawnPosition, updater.PreparedLocation?.Position);
        Assert.Equal(96f, updater.PreparedLocation?.ContentDistance);
        Assert.Null(Assert.Single(updater.m_pendingLocations).Value);
        Assert.Equal(1u, column.DirtySectionMask);
        Assert.True(updater.UpdateEvent.WaitOne(0));
        updater.UpdateEvent.Set();
    }

    static SubsystemTerrain CreateSubsystem(Terrain terrain) {
        BlockRegistryFixture.TestProject project = new(BlockRegistrySnapshot.Empty);
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(new SubsystemBlockBehaviors());
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        return new SubsystemTerrain { m_project = project, Terrain = terrain };
    }

    sealed class TrackingUpdater(SubsystemTerrain subsystem, List<string> released) : TerrainUpdater(subsystem) {
        public UpdateLocation? PreparedLocation { get; private set; }

        public override void UpdateFullySynchronously() => PreparedLocation = Assert.Single(m_pendingLocations).Value;

        public override void Dispose() {
            released.Add("updater");
            base.Dispose();
        }
    }

    sealed class ThrowingRenderer(List<string> released, InvalidOperationException failure) : TerrainRenderer {
        public override void Dispose() {
            released.Add("renderer");
            throw failure;
        }
    }

    sealed class TrackingTerrain(List<string> released) : Terrain {
        public override void Dispose() {
            released.Add("terrain");
            base.Dispose();
        }
    }

    sealed class TrackingStream(List<string> released) : MemoryStream {
        protected override void Dispose(bool disposing) {
            if (disposing) {
                released.Add("store");
            }
            base.Dispose(disposing);
        }
    }

    sealed class RegionFiles(Func<Stream> create) : IRegionFileSystem {
        public Stream OpenExisting(string name) => null;
        public Stream Create(string name) => create();
        public IEnumerable<string> ListFiles() => [];
        public bool Exists(string name) => false;
        public void Delete(string name) { }
        public void Move(string sourceName, string destinationName) => throw new NotSupportedException();
    }
}
