using Engine;
using Engine.Platform;
using Game;
using Survivalcraft.DedicatedServer.Hosting;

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
            startSession: () => DedicatedServerSession.Start(options.World, options.ListenAddress, options.Port),
            getPort: static session => session.Port,
            tick: static (session, deltaTime) => session.Tick(deltaTime),
            configureRuntime: () => {
                HostLogging.Initialize();
                StorageBackend.SetBackend(new DedicatedStorageBackend(options.DataDirectory));
                GameModStorage.Configure("data:", "data:/doc", discoverDynamicMods: false);
            });
    }

    sealed class DedicatedStorageBackend(string directory) : StorageBackend {
        protected override string GetDataDirectory(bool writeAccess) => directory;
    }
}
