using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class TerrainLightSamplerTest {
    const int LowerY = TerrainColumn.SliceHeight - 1;
    const int UpperY = TerrainColumn.SliceHeight;
    static readonly Point3 s_lower = new(-2 * TerrainColumn.Size + 5, LowerY, 3 * TerrainColumn.Size + 9);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UsesLowerLightWhileWaitingForTheUpperSection(bool client) {
        using Fixture fixture = new(client);
        fixture.SetLight(LowerY, 7);
        fixture.SetLight(UpperY, 11);
        fixture.SetReadySections(1);

        Assert.True(TerrainLightSampler.TryReadShaft(fixture.Terrain, s_lower, UpperY, out int lower, out int? upper));
        Assert.Equal(7, lower);
        Assert.Null(upper);

        fixture.SetReadySections(3);
        Assert.True(TerrainLightSampler.TryReadShaft(fixture.Terrain, s_lower, UpperY, out lower, out upper));
        Assert.Equal(7, lower);
        Assert.Equal(11, upper);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RequiresTheLowerSectionAndPublishedLight(bool client) {
        using Fixture fixture = new(client);
        fixture.SetLight(LowerY, 7);
        fixture.SetLight(UpperY, 11);
        fixture.SetReadySections(2);

        Assert.False(TerrainLightSampler.TryReadShaft(fixture.Terrain, s_lower, UpperY, out int lower, out int? upper));
        Assert.Equal(0, lower);
        Assert.Null(upper);

        fixture.SetReadySections(3);
        fixture.Column.State = TerrainColumnState.InvalidPropagatedLight;

        Assert.False(TerrainLightSampler.TryReadShaft(fixture.Terrain, s_lower, UpperY, out lower, out upper));
        Assert.Equal(0, lower);
        Assert.Null(upper);

        fixture.Column.State = TerrainColumnState.InvalidVertices1;
        Assert.True(TerrainLightSampler.TryReadShaft(fixture.Terrain, s_lower, UpperY, out lower, out upper));
        Assert.Equal(7, lower);
        Assert.Equal(11, upper);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KnownZeroLightIsAValidSampleForTheSameCell(bool client) {
        using Fixture fixture = new(client);
        fixture.SetReadySections(1);
        Assert.Null(fixture.Column.GetStoredVoxelChunk(0));

        Assert.True(TerrainLightSampler.TryReadShaft(fixture.Terrain, s_lower, LowerY, out int lower, out int? upper));
        Assert.Equal(0, lower);
        Assert.Equal(0, upper);
    }

    sealed class Fixture : IDisposable {
        readonly Func<bool> m_previousClient = NetworkManager.IsClientRunningFunc;
        readonly bool m_client;

        public Fixture(bool client) {
            m_client = client;
            Column = Terrain.AllocateColumn(-2, 3);
            Column.UsesLocalSectionStreaming = true;
            Column.State = TerrainColumnState.InvalidVertices1;
            Column.ThreadState = TerrainColumnState.InvalidVertices1;
            NetworkManager.IsClientRunningFunc = () => client;
        }

        public Terrain Terrain { get; } = new();
        public TerrainColumn Column { get; }

        public void SetLight(int y, int light) =>
            Terrain.SetCellValueFast(s_lower.X, y, s_lower.Z, Game.Terrain.MakeBlockValue(BuiltInBlocks.Air, light, 0));

        public void SetReadySections(uint ready) {
            Column.ResidentSectionMask = m_client ? 3u : ready;
            Column.NetworkSectionMask = m_client ? ready : 3u;
        }

        public void Dispose() {
            NetworkManager.IsClientRunningFunc = m_previousClient;
            Terrain.Dispose();
        }
    }
}
