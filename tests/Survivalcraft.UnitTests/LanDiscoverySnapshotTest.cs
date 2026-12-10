using System.Net;
using Game;
using Game.Network;
using Survivalcraft.Transport.Discovery;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class LanDiscoverySnapshotTest {
    [Fact]
    public void OversizedAdvertisementIsRejectedBeforeNetworkSend() {
        LanAdvertisement oversized = new(Guid.NewGuid(), 28887, new string('x', 1024), "Host", 1, 8);

        Assert.Throws<ArgumentOutOfRangeException>(() => LanDiscoveryProtocol.WriteAdvertisement(oversized));
        Assert.Throws<ArgumentNullException>(() => LanDiscoveryProtocol.WriteAdvertisement(null));
    }

    [Fact]
    public void RefreshReusesRoomListUntilAnAdvertisementActuallyChanges() {
        LanDiscovery discovery = new();
        Guid room = Guid.NewGuid();
        LanAdvertisement original = new(room, 28887, "World", "Host", 1, 8);
        discovery.RecordAdvertisement(original, IPAddress.Loopback, 0);
        IReadOnlyList<LanRoomInfo> initial = discovery.Rooms;

        discovery.RecordAdvertisement(original, IPAddress.Loopback, 4);
        discovery.ExpireRooms(6);
        Assert.Same(initial, discovery.Rooms);

        discovery.RecordAdvertisement(new(room, 28887, "World", "Host", 2, 8), IPAddress.Loopback, 6);
        IReadOnlyList<LanRoomInfo> changed = discovery.Rooms;
        Assert.NotSame(initial, changed);
        Assert.Equal(1, Assert.Single(initial).PlayerCount);
        Assert.Equal(2, Assert.Single(changed).PlayerCount);
        Assert.Same(changed, discovery.Rooms);

        discovery.ExpireRooms(12);
        Assert.Empty(discovery.Rooms);
    }
}
