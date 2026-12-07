using System.Collections;
using System.Reflection;
using Engine;
using Game;
using Game.Network;
using Survivalcraft.Multiplayer;
using Xunit;

namespace Survivalcraft.UnitTests;

[CollectionDefinition("Client dig predictions", DisableParallelization = true)]
public sealed class ClientDigPredictionCollection { }

[Collection("Client dig predictions")]
public sealed class NetworkDigPredictionTest : IDisposable {
    readonly Func<bool> m_originalClient = NetworkManager.IsClientRunningFunc;
    readonly Func<bool> m_originalServer = NetworkManager.IsServerRunningFunc;
    readonly Func<ClientSession> m_originalSession = NetworkManager.MySessionFunc;
    readonly Action<object> m_originalQueue = NetworkManager.QueueAction;
    readonly Terrain m_terrain = new();
    readonly TestMiner m_miner;
    readonly ComponentPlayer m_player;

    public NetworkDigPredictionTest() {
        ClientSession session = new() { PlayerIndex = 1 };
        NetworkManager.IsClientRunningFunc = static () => true;
        NetworkManager.IsServerRunningFunc = static () => false;
        NetworkManager.MySessionFunc = () => session;
        NetworkManager.QueueAction = static _ => { };
        NetworkDigConfirmationRuntime.Reset();

        m_miner = new TestMiner { m_subsystemTerrain = new SubsystemTerrain { Terrain = m_terrain } };
        m_player = new ComponentPlayer {
            PlayerData = new PlayerData { PlayerIndex = session.PlayerIndex },
            ComponentMiner = m_miner,
            ComponentCreatureModel = new TestCreatureModel { m_eyePosition = Vector3.Zero }
        };
        m_miner.ComponentPlayer = m_player;
    }

    [Fact]
    public void RetargetingAndCancelingDiscardsUnfinishedPredictions() {
        BeginDig(new CellFace(1, 2, 3, 0));
        BeginDig(new CellFace(1, 2, 3, 1));
        Assert.Equal(1, PendingCount);

        BeginDig(new CellFace(2, 2, 3, 0));
        Assert.Equal(1, PendingCount);

        SendDigEvent(ComponentPlayer.DigEvent.Cancel);
        Assert.Equal(0, PendingCount);
    }

    [Fact]
    public void CompletingOrRestartingDigAtTheSameCellPreservesThePendingConfirmation() {
        CellFace cell = new(1, 2, 3, 0);
        BeginDig(cell);
        NetworkDigConfirmationRuntime.ObserveBlockDug(m_miner, new BlockPlacementData { CellFace = cell }, 1);
        SendDigEvent(ComponentPlayer.DigEvent.End);
        Assert.Equal(1, PendingCount);

        BeginDig(cell);
        Assert.Equal(2, PendingCount);
        SendDigEvent(ComponentPlayer.DigEvent.Cancel);
        Assert.Equal(1, PendingCount);

        NetworkDigConfirmationRuntime.ObserveClientTerrainChange(cell.X, cell.Y, cell.Z, 0);
        Assert.Equal(0, PendingCount);
    }

    static int PendingCount => ((IDictionary)typeof(NetworkDigConfirmationRuntime)
        .GetField("s_clientPending", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!).Count;

    void BeginDig(CellFace cell) => NetworkDigConfirmationRuntime.ObserveMinerDig(m_miner, new TerrainRaycastResult { CellFace = cell });

    void SendDigEvent(ComponentPlayer.DigEvent digEvent) {
        m_player.digEvent = new ComponentPlayer.DigEventItem { digEvent = digEvent };
        new NetworkGameplayHooks().OnNetworkPlayerDig(m_player);
    }

    public void Dispose() {
        NetworkDigConfirmationRuntime.Reset();
        NetworkManager.IsClientRunningFunc = m_originalClient;
        NetworkManager.IsServerRunningFunc = m_originalServer;
        NetworkManager.MySessionFunc = m_originalSession;
        NetworkManager.QueueAction = m_originalQueue;
        m_terrain.Dispose();
    }

    sealed class TestCreatureModel : ComponentCreatureModel {
        public override void AnimateCreature() { }
    }

    sealed class TestMiner : ComponentMiner {
        public override bool TryGetDigOperation(TerrainRaycastResult raycastResult, out BlockPlacementData digValue, out long oldValue) {
            digValue = new BlockPlacementData { CellFace = raycastResult.CellFace };
            oldValue = 1;
            return true;
        }
    }
}
