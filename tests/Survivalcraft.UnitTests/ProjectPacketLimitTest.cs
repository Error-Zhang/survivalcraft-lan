using Game.Network;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ProjectPacketLimitTest {
    [Fact]
    public void OversizedProjectSnapshotIsRejectedBeforeEncoding() {
        ProjectPacket packet = new(new byte[ProjectPacket.MaximumProjectBytes + 1]);

        Assert.Throws<InvalidDataException>(() => PacketCodec.Encode(packet));
    }
}
