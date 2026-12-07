using Engine;

namespace Game.Network;

static class TerrainSerializerNet {
    public static TerrainStore Create() {
        string root = ModsManager.IsAndroid ? RunPath.AndroidFilePath : "app:/";
        return TerrainStore.CreateTransient(Storage.CombinePaths(root, "NetChunks3D"));
    }
}
