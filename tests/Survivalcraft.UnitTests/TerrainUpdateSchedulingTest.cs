using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainUpdateSchedulingTest {
    [Fact]
    public void ScheduledTargetsFollowStateChangesAndInPlaceDemandChanges() {
        using TerrainUpdater updater = CreateUpdater();
        using TerrainColumn first = new(null, 0, 0);
        using TerrainColumn second = new(null, 1, 0);
        first.ThreadState = TerrainColumnState.InvalidContents1;
        second.ThreadState = TerrainColumnState.InvalidContents1;
        updater.m_updateParameters.Chunks = [first, second];
        updater.UpdateLocations[0] = Location(9f, 0f, 20f);
        updater.UpdateLocations[1] = Location(16f, 8f, 8f);

        AssertScheduled(updater, first, TerrainColumnState.InvalidVertices1);

        first.ThreadState = TerrainColumnState.InvalidVertices1;
        first.WasUpgraded = true;
        AssertScheduled(updater, first, TerrainColumnState.Valid);
        Assert.Equal(TerrainColumnState.InvalidVertices1, first.UpgradedState);

        first.ThreadState = TerrainColumnState.Valid;
        AssertScheduled(updater, second, TerrainColumnState.Valid);
        first.DowngradedState = TerrainColumnState.InvalidLight;
        AssertScheduled(updater, first, TerrainColumnState.InvalidVertices1);
        Assert.Null(first.DowngradedState);

        updater.UpdateLocations[0] = Location(24f, 0f, 0f);
        AssertScheduled(updater, second, TerrainColumnState.Valid);
        updater.UpdateLocations.Clear();
        AssertScheduled(updater, null, TerrainColumnState.NotLoaded);
    }

    [Fact]
    public void EqualDistancesKeepLocationAndColumnOrderAfterReplacingColumns() {
        using TerrainUpdater updater = CreateUpdater();
        using TerrainColumn first = new(null, 0, 0) { ThreadState = TerrainColumnState.InvalidContents1 };
        using TerrainColumn second = new(null, 1, 0) { ThreadState = TerrainColumnState.InvalidContents1 };
        TerrainColumn[] columns = [first, second];
        updater.m_updateParameters.Chunks = columns;
        updater.UpdateLocations[0] = Location(16f, 0f, 8f);
        updater.UpdateLocations[1] = Location(16f, 8f, 8f);

        AssertScheduled(updater, first, TerrainColumnState.InvalidVertices1);
        columns[0] = second;
        columns[1] = first;
        AssertScheduled(updater, second, TerrainColumnState.InvalidVertices1);

        updater.UpdateLocations[0] = Location(16f, 8f, 8f);
        AssertScheduled(updater, second, TerrainColumnState.Valid);
    }

    [Fact]
    public void ClientColumnBecomesEligibleWhenNetworkSectionsArrive() {
        using TerrainUpdater updater = CreateUpdater();
        using TerrainColumn incoming = new(null, 0, 0);
        updater.m_updateParameters.Chunks = [incoming];
        updater.UpdateLocations[0] = Location(8f, 12f, 12f);
        Func<bool> previousClient = NetworkManager.IsClientRunningFunc;
        try {
            NetworkManager.IsClientRunningFunc = static () => true;
            AssertScheduled(updater, null, TerrainColumnState.NotLoaded);
            incoming.ThreadState = TerrainColumnState.InvalidVertices1;
            AssertScheduled(updater, incoming, TerrainColumnState.Valid);
            incoming.DowngradedState = TerrainColumnState.NotLoaded;
            AssertScheduled(updater, null, TerrainColumnState.NotLoaded);
        }
        finally {
            NetworkManager.IsClientRunningFunc = previousClient;
        }
    }

    static TerrainUpdater.UpdateLocation Location(float x, float visibility, float content) => new() {
        Position = new Vector3(x, 0f, 8f),
        VisibilityDistance = visibility,
        ContentDistance = content
    };

    static void AssertScheduled(TerrainUpdater updater, TerrainColumn expected, TerrainColumnState expectedState) {
        Assert.Same(expected, updater.ScheduleTerrainUpdate(out TerrainColumnState actualState));
        Assert.Equal(expectedState, actualState);
        Assert.Same(expected, updater.FindBestChunkToUpdate(out TerrainColumnState scalarState));
        Assert.Equal(expectedState, scalarState);
    }

    static TerrainUpdater CreateUpdater() {
        BlockRegistryFixture.TestProject project = new(BlockRegistrySnapshot.Empty);
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(new SubsystemBlockBehaviors());
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        return new TerrainUpdater(new SubsystemTerrain { m_project = project });
    }
}
