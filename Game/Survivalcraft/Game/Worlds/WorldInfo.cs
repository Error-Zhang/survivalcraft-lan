namespace Game {
    public class WorldInfo {
        List<PlayerInfo> m_playerInfos;

        public string DirectoryName { get; internal set; } = string.Empty;

        public long Size { get; internal set; }

        public DateTime LastSaveTime { get; internal set; }

        public string SerializationVersion { get; internal set; } = string.Empty;

        public string APIVersion { get; internal set; } = string.Empty;

        public WorldSettings WorldSettings { get; internal set; } = new();

        public Engine.ReadOnlyList<PlayerInfo> PlayerInfos => new(m_playerInfos ??= []);

        internal void AddPlayerInfo(PlayerInfo playerInfo) {
            ArgumentNullException.ThrowIfNull(playerInfo);
            (m_playerInfos ??= []).Add(playerInfo);
        }
    }
}
