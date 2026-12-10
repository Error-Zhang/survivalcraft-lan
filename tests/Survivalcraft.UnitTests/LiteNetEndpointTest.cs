using Survivalcraft.Transport.LiteNetLib;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class LiteNetEndpointTest {
    [Fact]
    public void InvalidListenPortIsRejectedBeforeSocketCreation() {
        LiteNetEndpoint endpoint = new(null, channels: 1, disconnectTimeout: 1000);

        Assert.Throws<ArgumentOutOfRangeException>(() => endpoint.TryStart(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => endpoint.TryStart(ushort.MaxValue + 1));
    }
}
