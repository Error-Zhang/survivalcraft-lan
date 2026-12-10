using System;
using Engine;
using Engine.Platform;
using Survivalcraft.Authoritative.Contracts;

namespace Game;

/// <summary>
/// 专用服务器使用的权威游戏宿主入口。
/// </summary>
public static class DedicatedServerHost {
    /// <summary>
    /// 配置专用服务器使用的数据目录和存储后端。
    /// </summary>
    public static void ConfigureRuntime(string dataDirectory) {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        HostLogging.Initialize();
        StorageBackend.SetBackend(new DedicatedStorageBackend(dataDirectory));
        GameModStorage.Configure("data:", "data:/doc", discoverDynamicMods: false);
    }

    /// <summary>
    /// 启动一个无窗口的权威世界会话。
    /// </summary>
    public static IAuthoritativeServerSession Start(DedicatedServerOptions options) {
        ArgumentNullException.ThrowIfNull(options);
        return DedicatedServerSession.Start(
            options.World,
            options.ListenAddress,
            options.Port,
            options.AutosaveInterval);
    }

    sealed class DedicatedStorageBackend(string directory) : StorageBackend {
        protected override string GetDataDirectory(bool writeAccess) => directory;
    }
}
