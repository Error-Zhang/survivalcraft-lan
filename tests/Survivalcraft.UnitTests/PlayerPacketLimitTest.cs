using Game.Network;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class PlayerPacketLimitTest {
    [Fact]
    public void PlayerDataPacketRejectsAnOversizedMessagePackPayload() {
        PlayerCreatePacket packet = new() { m_vd = new TemplatesDatabase.ValuesDictionary() };
        packet.m_vd.SetValue("Large", new string('x', PlayerPacketBase.MaximumPlayerDataBytes));

        Assert.Throws<InvalidDataException>(() => PacketCodec.Encode(packet));
    }
}
