using Engine;
using Engine.Platform;
using Game;
using Survivalcraft.DedicatedServer.Hosting;
using Survivalcraft.ServerRuntime;

namespace Survivalcraft.DedicatedServer;

internal static class Program {
    static int Main(string[] args) {
        if (args is ["--help" or "-h"]) {
            Console.WriteLine("Survivalcraft.DedicatedServer [--world <name>] [--data-dir <path>] [--listen-address <ipv4>] [--port <0-65535>]");
            return 0;
        }

        try {
            return Run(DedicatedServerOptions.Parse(args));
        }
        catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    static int Run(DedicatedServerOptions options) {
        DedicatedServerHost host = new(options);
        return host.Run(
            startSession: () => new GameSessionAdapter(DedicatedServerSession.Start(options.World, options.ListenAddress, options.Port)),
            configureRuntime: () => {
                HostLogging.Initialize();
                StorageBackend.SetBackend(new DedicatedStorageBackend(options.DataDirectory));
                GameModStorage.Configure("data:", "data:/doc", discoverDynamicMods: false);
            });
    }

    sealed class DedicatedStorageBackend(string directory) : StorageBackend {
        protected override string GetDataDirectory(bool writeAccess) => directory;
    }

    sealed class GameSessionAdapter(DedicatedServerSession session) : IAuthoritativeServerSession {
        public int Port => session.Port;

        public void Tick(float deltaTime) => session.Tick(deltaTime);

        public void Dispose() => session.Dispose();
    }
}
