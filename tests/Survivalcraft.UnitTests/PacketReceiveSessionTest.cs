using Engine;
using Game;
using Game.Network;
using Survivalcraft.Transport;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class PacketReceiveSessionTest {
    [Fact]
    public void AssemblesEachSessionIndependently() {
        var (data, frames) = MakeFragments();
        PacketReceiveSession first = new();
        PacketReceiveSession second = new();

        Assert.Null(Receive(first, frames.AsSpan()[..^1]));
        Assert.False(second.TryReassemble(frames[^1], out _));
        Assert.True(first.TryReassemble(frames[^1], out byte[] firstPayload));
        Assert.Equal(data, firstPayload);
        Assert.Equal(data, Receive(second, frames.AsSpan()[..^1]));
    }

    [Fact]
    public void DropsPendingFragmentsWhenASessionEndsOrExpires() {
        var (data, frames) = MakeFragments();
        PacketReceiveSession disconnected = new();
        PacketReceiveSession expired = new();

        Assert.Null(Receive(disconnected, frames.AsSpan()[..^1]));
        disconnected.DiscardFragments();
        Assert.False(disconnected.TryReassemble(frames[^1], out _));
        Assert.Equal(data, Receive(disconnected, frames.AsSpan()[..^1]));

        Assert.Null(Receive(expired, frames.AsSpan()[..^1]));
        expired.CleanupFragments(Time.RealTime + 16);
        Assert.False(expired.TryReassemble(frames[^1], out _));
    }

    static (byte[] Data, byte[][] Frames) MakeFragments() {
        byte[] data = new byte[65_537];
        for (int i = 0; i < data.Length; i++) {
            data[i] = (byte)i;
        }
        byte[][] frames = PacketFragmenter.Fragment(data, GameRuntimeServices.Application.ServerRuntimeOptions.NetworkChunkSize).ToArray();
        Assert.True(frames.Length > 1);
        return (data, frames);
    }

    static byte[] Receive(PacketReceiveSession session, ReadOnlySpan<byte[]> frames) {
        byte[] result = null;
        foreach (byte[] frame in frames) {
            if (session.TryReassemble(frame, out byte[] payload)) {
                result = payload;
            }
        }
        return result;
    }
}
