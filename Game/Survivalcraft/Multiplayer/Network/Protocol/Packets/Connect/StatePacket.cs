using GameEntitySystem;

namespace Game.Network;

public class StatePacket : ClientPacketBase {
    public override byte ID => (byte)PacketType.StateInfo;
    public override NetworkState MinNeedState => NetworkState.NotConnected;
    public int m_playerIndex;
    public NetworkState m_state;

    public StatePacket() { }

    public StatePacket(int playerIndex, NetworkState clientStage) {
        m_playerIndex = playerIndex;
        m_state = clientStage;
    }

    public override void Serialize(PacketSerializer archive) {
        SerializePlayerIndex(archive, ref m_playerIndex);
        archive.Enum(ref m_state);
    }

    public override void Handle(bool isServer) {
        if (!isServer || From is not ClientSession session || GameManager.Project is not Project project
            || !CanChangeState(session.NetworkState, m_state)) {
            return;
        }

        session.NetworkState = m_state;
        NetworkManager.Queue(new StatePacket(session.PlayerIndex, m_state) { Except = session });

        if (m_state == NetworkState.ProjectLoaded) {
            // 主机每次加入只同步一份完整实体快照。
            NetworkManager.Queue(new EntityLoadPacket([..project.Entities]) { To = session });
            project.FindSubsystem<SubsystemNetwork>(throwOnError: true).MakePlayerEntityOnline(session, out _);
            return;
        }

        SubsystemGameInfo gameInfo = project.FindSubsystem<SubsystemGameInfo>(throwOnError: true);
        ComponentPlayer player = session.GetPlayerData()?.ComponentPlayer;
        if (player != null && gameInfo.WorldSettings.Rules.GameMode != GameMode.Creative) {
            player.ComponentHealth.IsInvulnerable = m_state == NetworkState.LoadTerrain;
        }
        if (m_state == NetworkState.Playing) {
            foreach (Entity entity in project.Entities) {
                foreach (IInventory inventory in entity.FindComponents<IInventory>()) {
                    if (inventory is ComponentClothing clothing) {
                        NetworkManager.Queue(new ClothingSyncPacket(clothing) { To = session });
                    }
                    else {
                        NetworkManager.Queue(new InventorySyncPacket(inventory) { To = session });
                    }
                }
            }
        }
    }

    static bool CanChangeState(NetworkState current, NetworkState requested) => requested switch {
        NetworkState.ProjectLoaded => current == NetworkState.Connected,
        // 重生时客户端可以重新进入等待地形状态，然后回到游戏。
        NetworkState.LoadTerrain => current is NetworkState.ProjectLoaded or NetworkState.Playing,
        NetworkState.Playing => current is NetworkState.ProjectLoaded or NetworkState.LoadTerrain or NetworkState.Playing,
        _ => false
    };
}
