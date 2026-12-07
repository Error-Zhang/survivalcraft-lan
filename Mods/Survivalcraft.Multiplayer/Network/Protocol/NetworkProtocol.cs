namespace Game.Network;

internal static class NetworkProtocol {
    // 前段跟随世界格式，后段仅在联机数据格式变化时递增。
    internal const string Version = WorldsManager.ProjectFormatVersion + ".3";
}
