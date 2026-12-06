using Game;
using Game.Network;
using GameEntitySystem;
using Survivalcraft.Multiplayer;
using Xunit;

namespace Survivalcraft.UnitTests;

[CollectionDefinition("Player interaction packets", DisableParallelization = true)]
public sealed class PlayerInteractionPacketCollection { }

[Collection("Player interaction packets")]
public sealed class PlayerInteractPacketTest {
    [Fact]
    public void IdleEventsAreSkippedAndPlacementPredictionReachesObservers() {
        Project previousProject = GameManager.m_project;
        Action<object> previousQueue = NetworkManager.QueueAction;
        Func<bool> previousClient = NetworkManager.IsClientRunningFunc;
        Func<bool> previousServer = NetworkManager.IsServerRunningFunc;
        Func<ClientSession> previousSession = NetworkManager.MySessionFunc;
        List<PlayerInteractPacket> packets = [];
        ClientSession session = new() { PlayerIndex = 3 };
        PlayerData data = new() { PlayerIndex = session.PlayerIndex };
        CellFace placedCell = new(4, 5, 6, 0);
        long placedValue = Terrain.MakeBlockValue(4095, 0, 1 << 17);
        ComponentPlayer player = new() {
            PlayerData = data,
            ComponentMiner = new ComponentMiner {
                LastPlacementOperation = new ComponentMiner.PlacementOperation { CellFace = placedCell, Value = placedValue }
            }
        };
        data.ComponentPlayer = player;
        Project project = new();
        project.RegisterSubsystem(new SubsystemPlayers { m_playersData = [data] });
        NetworkModLoader loader = new();
        try {
            NetworkPlaceConfirmationRuntime.Reset();
            GameManager.m_project = project;
            NetworkManager.QueueAction = packet => packets.Add(Assert.IsType<PlayerInteractPacket>(packet));
            NetworkManager.IsClientRunningFunc = static () => true;
            NetworkManager.IsServerRunningFunc = static () => false;
            NetworkManager.MySessionFunc = () => session;

            loader.OnNetworkPlayerInteract(player);
            player.interactEvent.interactEvent = ComponentPlayer.InteractEvent.Start;
            loader.OnNetworkPlayerInteract(player);
            Assert.Empty(packets);

            player.interactEvent.action = ComponentPlayer.InteractAction.Place;
            loader.OnNetworkPlayerInteract(player);
            PlayerInteractPacket placement = Assert.Single(packets);
            Assert.True(placement.m_hasPlacePrediction);
            Assert.Equal(1, placement.m_placeActionId);
            Assert.Equal(placedCell, placement.m_placeCellFace);
            Assert.Equal(placedValue, placement.m_placeExpectedValue);

            packets.Clear();
            NetworkManager.IsClientRunningFunc = static () => false;
            NetworkManager.IsServerRunningFunc = static () => true;
            new PlayerInteractPacket { m_fromPlayerIndex = data.PlayerIndex, From = session }.Handle(isServer: true);
            new PlayerInteractPacket {
                m_fromPlayerIndex = data.PlayerIndex, From = session, m_interactEvent = ComponentPlayer.InteractEvent.Start
            }.Handle(isServer: true);
            Assert.Empty(packets);

            placement.From = session;
            placement.Handle(isServer: true);
            Assert.Same(placement, Assert.Single(packets));
            Assert.Same(session, placement.Except);
        }
        finally {
            NetworkPlaceConfirmationRuntime.Reset();
            NetworkManager.MySessionFunc = previousSession;
            NetworkManager.IsServerRunningFunc = previousServer;
            NetworkManager.IsClientRunningFunc = previousClient;
            NetworkManager.QueueAction = previousQueue;
            GameManager.m_project = previousProject;
        }
    }
}
