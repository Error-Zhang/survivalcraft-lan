using System;
using Game;
using Survivalcraft.Authoritative.Contracts;

namespace Survivalcraft.DedicatedServer.GameAdapter;

/// <summary>
/// 将 Game 的权威世界会话接入独立服务器进程契约。
/// </summary>
public static class DedicatedServerGameAdapter {
    public static IAuthoritativeServerSession Start(DedicatedServerOptions options) {
        return DedicatedServerHost.Start(options);
    }

    public static void ConfigureRuntime(string dataDirectory) {
        DedicatedServerHost.ConfigureRuntime(dataDirectory);
    }
}
