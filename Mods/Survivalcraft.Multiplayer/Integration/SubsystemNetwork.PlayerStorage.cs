using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game.Network;

public partial class SubsystemNetwork {
    string PlayerStorageDirectory => Storage.CombinePaths(m_subsystemGameInfo.DirectoryName, "PlayerEntities");

    public bool CheckPlayerDataExists(Guid guid, out string entityFilePath) {
        string directory = PlayerStorageDirectory;
        entityFilePath = Storage.CombinePaths(directory, $"{guid}.json");
        if (Storage.FileExists(entityFilePath)) {
            return true;
        }
        entityFilePath = Storage.CombinePaths(directory, $"{guid}.dat");
        return Storage.FileExists(entityFilePath);
    }

    public ValuesDictionary LoadSavedPlayerDictionary(string entityFilePath) {
        ValuesDictionary snapshot = new();
        using Stream stream = Storage.OpenFile(entityFilePath, OpenFileMode.Read);
        if (entityFilePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) {
            using StreamReader reader = new(stream);
            snapshot.ApplyOverridesUseJson(reader.ReadToEnd(), out _);
        }
        else if (entityFilePath.EndsWith(".dat", StringComparison.OrdinalIgnoreCase)) {
            byte[] data = new byte[stream.Length];
            stream.ReadExactly(data);
            snapshot.ApplyOverridesUseMessagePack(data);
        }
        return snapshot;
    }

    public virtual void SavePlayerEntity(ComponentPlayer componentPlayer, Guid guid) {
        try {
            EntityData entity = Project.SaveEntities([componentPlayer.Entity]).EntitiesData[0];
            WritePlayerEntity(entity, componentPlayer.PlayerData, guid);
        }
        catch (Exception error) {
            Log.Warning($"保存玩家 {guid} 失败。{error.Message}");
        }
    }

    void TryWritePlayerEntity(EntityData entity, PlayerData player, Guid guid) {
        try {
            WritePlayerEntity(entity, player, guid);
        }
        catch (Exception error) {
            Log.Warning($"保存玩家 {guid} 失败。{error.Message}");
        }
    }

    void WritePlayerEntity(EntityData entity, PlayerData player, Guid guid) {
        ValuesDictionary entityValues = new();
        ValuesDictionary playerValues = new();
        entity.Save(entityValues);
        player.Save(playerValues);
        ValuesDictionary snapshot = new() { { "Entity", entityValues }, { "Data", playerValues } };
        string directory = PlayerStorageDirectory;
        Storage.CreateDirectory(directory);
        string destination = Storage.CombinePaths(directory, $"{guid}.json");
        string pending = $"{destination}.{Guid.NewGuid():N}.tmp";
        try {
            Storage.WriteAllText(pending, snapshot.ToJsonText());
            Storage.MoveFile(pending, destination);
        }
        finally {
            Storage.TryDeleteFile(pending);
        }
    }
}
