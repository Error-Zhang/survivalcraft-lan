using System;
using Engine;
using Engine.Platform;
using Game;
using Survivalcraft.ServerRuntime;

namespace Survivalcraft.DedicatedServer.GameAdapter;

/// <summary>
/// 将 Game 的权威世界会话接入独立服务器进程契约。
/// </summary>
public static class DedicatedServerGameAdapter {
    public static IAuthoritativeServerSession Start(DedicatedServerOptions options) {
        ArgumentNullException.ThrowIfNull(options);
        return new GameSessionAdapter(DedicatedServerSession.Start(
            options.World,
            options.ListenAddress,
            options.Port,
            options.AutosaveInterval));
    }

    public static void ConfigureRuntime(string dataDirectory) {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        HostLogging.Initialize();
        StorageBackend.SetBackend(new DedicatedStorageBackend(dataDirectory));
        GameModStorage.Configure("data:", "data:/doc", discoverDynamicMods: false);
    }

    sealed class GameSessionAdapter(DedicatedServerSession session) : IAuthoritativeServerSession {
        public int Port => session.Port;

        public void Tick(float deltaTime) => session.Tick(deltaTime);

        public void Dispose() => session.Dispose();
    }

    sealed class DedicatedStorageBackend(string directory) : StorageBackend {
        protected override string GetDataDirectory(bool writeAccess) => directory;
    }
}
