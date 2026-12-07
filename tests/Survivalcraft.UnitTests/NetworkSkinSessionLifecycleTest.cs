using Game.Network;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class NetworkSkinSessionLifecycleTest {
    [Fact]
    public void RetiredSkinRequestsDoNotKeepSessionsOrReplyNames() {
        RequestSkinPacket.ClearPendingSessions();
        try {
            RequestSkinPacket packet = new() { SkinName = "skin-that-does-not-exist" };
            packet.From = new ClientSession {
                PlayerIndex = 3,
                NetworkState = NetworkState.ProjectLoaded
            };
            packet.Handle(isServer: true);

            Assert.Equal(1, RequestSkinPacket.PendingSessionCount);
            Assert.Contains("skin-that-does-not-exist", CharacterSkinsManager.waitReplyList);

            RequestSkinPacket.ClearPendingSessions();

            Assert.Equal(0, RequestSkinPacket.PendingSessionCount);
            Assert.DoesNotContain("skin-that-does-not-exist", CharacterSkinsManager.waitReplyList);
        }
        finally {
            RequestSkinPacket.ClearPendingSessions();
        }
    }

    [Fact]
    public void RetiringOneSessionKeepsOtherSkinRequests() {
        RequestSkinPacket.ClearPendingSessions();
        try {
            ClientSession first = new() { PlayerIndex = 3, NetworkState = NetworkState.ProjectLoaded };
            ClientSession second = new() { PlayerIndex = 4, NetworkState = NetworkState.ProjectLoaded };
            new RequestSkinPacket { SkinName = "shared-missing-skin", From = first }.Handle(isServer: true);
            new RequestSkinPacket { SkinName = "shared-missing-skin", From = second }.Handle(isServer: true);

            Assert.Equal(2, RequestSkinPacket.PendingSessionCount);
            RequestSkinPacket.RemovePendingSession(first);

            Assert.Equal(1, RequestSkinPacket.PendingSessionCount);
            Assert.Contains("shared-missing-skin", CharacterSkinsManager.waitReplyList);
        }
        finally {
            RequestSkinPacket.ClearPendingSessions();
        }
    }
}
