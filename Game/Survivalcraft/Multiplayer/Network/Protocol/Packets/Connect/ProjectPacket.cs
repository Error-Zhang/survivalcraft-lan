using Engine;

namespace Game.Network;

public class ProjectPacket : Packet {
    public const int MaximumProjectBytes = 64 * 1024 * 1024;
    public override byte ID => (byte)PacketType.VersionedProjectInfo;
    public override NetworkState MinNeedState => NetworkState.NotConnected;

    public byte[] m_projectData;
    string m_protocolVersion = NetworkProtocol.Version;

    public ProjectPacket() {
    }

    public ProjectPacket(byte[] projectData) {
        m_projectData = projectData;
    }

    public override void Serialize(PacketSerializer archive) {
        archive.Value(ref m_protocolVersion);
        int projectLength = archive.IsWriting ? m_projectData.Length : 0;
        if (projectLength < 0 || projectLength > MaximumProjectBytes) {
            throw new InvalidDataException($"联机世界快照超过大小限制：{projectLength}。");
        }
        archive.Value(ref projectLength);
        byte[] projectData = archive.IsWriting ? m_projectData : null;
        archive.Raw(ref projectData, projectLength);
        if (archive.IsReading) {
            m_projectData = projectData;
        }
    }

    public override void Handle(bool isServer) {
        ClientSession session = From;
        if (isServer || !IsWaitingForProject(session)) {
            return;
        }
        if (m_protocolVersion != NetworkProtocol.Version) {
            string message = $"联机协议版本不匹配。客户端为 {NetworkProtocol.Version}，主机为 {m_protocolVersion}。";
            Dispatcher.Dispatch(() => {
                if (!IsWaitingForProject(session)) {
                    return;
                }
                NetworkManager.Stop();
                ScreensManager.SwitchScreen("MainMenu");
                DialogsManager.Alert("联机协议版本不匹配", message);
            });
            return;
        }
        if (ScreensManager.FindScreen<GameLoadingScreen>("GameLoading")?.ReplyCall(session, m_projectData) == true) {
            session.NetworkState = NetworkState.Connected;
        }
    }

    static bool IsWaitingForProject(ClientSession session) =>
        session?.NetworkState == NetworkState.NotConnected && ReferenceEquals(NetworkManager.MySession, session);
}

