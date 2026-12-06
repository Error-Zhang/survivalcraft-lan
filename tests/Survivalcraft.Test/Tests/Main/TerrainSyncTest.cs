using System;
using System.Threading.Tasks;
using Xunit;

namespace Survivalcraft.Test;

[TestCaseOrderer("Survivalcraft.Test.PriorityOrderer", "Survivalcraft.Test")]
public sealed class TerrainSyncTest : IClassFixture<GameFixture> {
    private readonly GameFixture fixture;
    private GameContext server => fixture.Server;
    private GameContext client => fixture.Client;
    private GameContext spectator => fixture.Spectator;

    private static TerrainSyncTools.TerrainColumnTarget target;

    public TerrainSyncTest(GameFixture fixture) {
        this.fixture = fixture;
    }

    [Fact, TestOrder(Priority = 1)]
    public async Task TestInitialChunkSnapshotSyncsToClient() {
        await GameTools.CreateTestWorld(server, "terrain-chunk-sync");
        target = await TerrainSyncTools.PaintChunkPatternAsync(server);
        Assert.True(target.SampleY > 0, $"Server did not return a valid terrain target. State={target.Raw}");

        TerrainSyncTools.TerrainColumnFingerprint serverFingerprint =
            await TerrainSyncTools.WaitForLoadedChunkAsync(server, target);
        Assert.True(serverFingerprint.Loaded, $"Server terrain chunk was not loaded. State={serverFingerprint.Raw}");
        Assert.Equal((1 << 17) | 2, serverFingerprint.D1);

        await TerrainSyncTools.ConnectTestServerAsync(client, server.GamePort);
        Assert.True(await TerrainSyncTools.WaitForMainPlayerAsync(client), "Client main player was not ready.");

        (TerrainSyncTools.TerrainColumnFingerprint expectedFingerprint, TerrainSyncTools.TerrainColumnFingerprint clientFingerprint) =
            await TerrainSyncTools.WaitForMatchingChunkFingerprintAsync(server, client, target);

        if (!TerrainSyncTools.FingerprintsMatch(expectedFingerprint, clientFingerprint)) {
            string diagnostics = await TerrainSyncTools.BuildTerrainSyncDiagnosticsReportAsync(server, client, target);
            Assert.Fail($"Initial chunk snapshot did not sync. Server={expectedFingerprint.Raw}, Client={clientFingerprint.Raw}{Environment.NewLine}{diagnostics}");
        }
    }

    [Fact, TestOrder(Priority = 2)]
    public async Task TestCellChangeAfterChunkLoadSyncsToClient() {
        Assert.True(target.SampleY > 0, "Terrain chunk target was not initialized by the first test.");

        TerrainSyncTools.TerrainCellState changed = await TerrainSyncTools.ChangePatternCellAsync(server, target);
        Assert.True(changed.Value != 0, $"Server did not change the terrain cell. State={changed.Raw}");
        Assert.Equal((1 << 17) | 9, changed.Data);

        TerrainSyncTools.TerrainColumnFingerprint serverFingerprint =
            await TerrainSyncTools.WaitForLoadedChunkAsync(server, target);
        Assert.Equal(changed.Value, serverFingerprint.V2);

        TerrainSyncTools.TerrainColumnFingerprint clientFingerprint =
            await TerrainSyncTools.WaitForChunkCellSamplesAsync(client, target, serverFingerprint);

        if (!TerrainSyncTools.CellSamplesMatch(serverFingerprint, clientFingerprint)) {
            string diagnostics = await TerrainSyncTools.BuildTerrainSyncDiagnosticsReportAsync(server, client, target);
            Assert.Fail($"Incremental cell change did not sync. Server={serverFingerprint.Raw}, Client={clientFingerprint.Raw}{Environment.NewLine}{diagnostics}");
        }
    }

    [Fact, TestOrder(Priority = 3)]
    public async Task TestLateJoinerReceivesModifiedChunkSnapshot() {
        Assert.True(target.SampleY > 0, "Terrain chunk target was not initialized by the first test.");

        TerrainSyncTools.TerrainColumnFingerprint serverFingerprint =
            await TerrainSyncTools.WaitForLoadedChunkAsync(server, target);
        Assert.True(serverFingerprint.Loaded, $"Server terrain chunk was not loaded. State={serverFingerprint.Raw}");

        await TerrainSyncTools.ConnectSpectatorAsync(spectator, server.GamePort);

        TerrainSyncTools.TerrainColumnFingerprint spectatorFingerprint =
            await TerrainSyncTools.WaitForChunkFingerprintAsync(spectator, target, serverFingerprint);

        if (!TerrainSyncTools.FingerprintsMatch(serverFingerprint, spectatorFingerprint)) {
            string diagnostics = await TerrainSyncTools.BuildTerrainSyncDiagnosticsReportAsync(server, client, target, spectator);
            Assert.Fail($"Late joiner did not receive the modified chunk snapshot. Server={serverFingerprint.Raw}, Spectator={spectatorFingerprint.Raw}{Environment.NewLine}{diagnostics}");
        }
    }

    [Fact, TestOrder(Priority = 4)]
    public async Task TestVerticalTravelLoadsOnlyNearbySectionsInTheSameColumn() {
        const int highAltitude = 248;
        TerrainSyncTools.TerrainColumnTarget high = target with { SampleY = highAltitude };
        Assert.InRange(target.SampleY, 1, 87);
        Assert.True(await TerrainSyncTools.IsSectionLoadedAsync(client, target));
        Assert.False(await TerrainSyncTools.IsSectionLoadedAsync(client, high));

        await TerrainSyncTools.RequestChunkSyncAsync(client, high);
        await TestWaiter.UntilAsync(
            async () => await TerrainSyncTools.IsSectionLoadedAsync(client, high)
                && !await TerrainSyncTools.IsSectionLoadedAsync(client, target),
            reachedHeight => reachedHeight,
            TestTimeouts.LongEventually,
            "Client did not load the high section and evict the low section in the same column.");

        TerrainSyncTools.TerrainColumnFingerprint highFingerprint = await TerrainSyncTools.GetChunkFingerprintAsync(client, high);
        Assert.True(highFingerprint.Loaded);
        Assert.Equal(0, highFingerprint.C1);
    }

    [Fact]
    public void Dispose() {
        fixture.ThrowIfAnyContextHasError();
    }
}
