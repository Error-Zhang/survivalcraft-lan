using Engine;

namespace Game.Network;

public class ProjectPacket : Packet {
    public override byte ID => (byte)PacketType.VersionedProjectInfo;
    public override NetworkState MinNeedState => NetworkState.NotConnected;

    public byte[] m_projectData;
    string m_worldFormatVersion = WorldsManager.ProjectFormatVersion;

    public ProjectPacket() {
    }

    public ProjectPacket(byte[] projectData) {
        m_projectData = projectData;
    }

    public override void Serialize(PacketSerializer archive) {
        archive.Value(ref m_worldFormatVersion);
        int projectLength = archive.IsWriting ? m_projectData.Length : 0;
        archive.Value(ref projectLength);
        byte[] projectData = archive.IsWriting ? m_projectData : null;
        archive.Raw(ref projectData, projectLength);
        if (archive.IsReading) {
            m_projectData = projectData;
        }
    }

    public override void Handle(bool isServer) {
        if (isServer) {
            return;
        }
        if (m_worldFormatVersion != WorldsManager.ProjectFormatVersion) {
            string message = $"联机地形版本不匹配。客户端为 {WorldsManager.ProjectFormatVersion}，主机为 {m_worldFormatVersion}。";
            Dispatcher.Dispatch(() => {
                NetworkManager.Stop();
                ScreensManager.SwitchScreen("MainMenu");
                DialogsManager.Alert("联机地形版本不匹配", message);
            });
            return;
        }
        NetworkManager.SetState(NetworkState.Connected);
        ScreensManager.FindScreen<GameLoadingScreen>("GameLoading").ReplyCall(m_projectData);
    }
}

