using System.Runtime.ExceptionServices;
using Engine;
using TemplatesDatabase;

namespace Game {
    public partial class SubsystemTerrain {
        const int FirstSaveLocation = -1000000;
        const float SaveContentDistance = 96f;

        int m_disposed;

        void InitializeTerrainStore() {
            TerrainStore store = NetworkManager.IsClientRunning
                ? NetworkManager.CreateTerrainSerializerNet() ?? new TerrainStore(SubsystemGameInfo.DirectoryName)
                : new TerrainStore(SubsystemGameInfo.DirectoryName);
            TerrainSerializer = store;
            store.LoadFailed += GameManager.OnTerrainLoadFailed;
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            ModsManager.HookAction(nameof(ModLoader.BeforeTerrainSave), loader => loader.BeforeTerrainSave(this));
            TerrainUpdater updater = TerrainUpdater;
            int nextLocation = FirstSaveLocation;
            try {
                AddDeterministicSaveUpdateLocations(updater, ref nextLocation);
                updater.UpdateFullySynchronously();
                AutoResetEvent updateEvent = updater.UpdateEvent;
                updateEvent.WaitOne();
                try {
                    foreach (TerrainColumn column in Terrain.AllocatedColumns) {
                        TerrainSerializer.SaveChunk(column);
                    }
                }
                finally {
                    updateEvent.Set();
                }
            }
            finally {
                // 临时加载位置仅用于本次存档，在成功与失败路径上都撤销。
                for (int location = FirstSaveLocation; location < nextLocation; location++) {
                    updater.RemoveUpdateLocation(location);
                }
            }
        }

        void AddDeterministicSaveUpdateLocations(TerrainUpdater updater, ref int location) {
            SubsystemPlayers players = Project.FindSubsystem<SubsystemPlayers>();
            if (players == null) {
                return;
            }

            updater.SetUpdateLocation(location++, players.GlobalSpawnPosition, 0f, SaveContentDistance);
            foreach (PlayerData player in players.PlayersData.OrderBy(player => player.PlayerIndex)) {
                updater.SetUpdateLocation(location++, player.SpawnPosition, 0f, SaveContentDistance);
                Vector3 position = player.ComponentPlayer?.ComponentBody.Position ?? player.SpawnPosition;
                updater.SetUpdateLocation(location++, position, 0f, SaveContentDistance);
            }
        }

        public override void Dispose() {
            if (Interlocked.Exchange(ref m_disposed, 1) != 0) {
                return;
            }

            List<Exception> errors = null;
            // 地形更新线程可能仍在读取渲染器、存档和列数据，先等待它停止。
            Cleanup(() => TerrainUpdater?.Dispose());
            Cleanup(() => TerrainRenderer?.Dispose());
            Cleanup(() => {
                if (TerrainSerializer is TerrainStore store) {
                    store.LoadFailed -= GameManager.OnTerrainLoadFailed;
                    store.Dispose();
                }
            });
            Cleanup(() => Terrain?.Dispose());

            if (errors is [Exception error]) {
                ExceptionDispatchInfo.Throw(error);
            }
            if (errors != null) {
                throw new AggregateException("地形资源释放失败。", errors);
            }

            void Cleanup(Action release) {
                try {
                    release();
                }
                catch (Exception error) {
                    (errors ??= []).Add(error);
                }
            }
        }
    }
}
