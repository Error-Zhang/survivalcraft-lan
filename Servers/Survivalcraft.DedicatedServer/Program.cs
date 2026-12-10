using Engine;
using Engine.Platform;
using Survivalcraft.DedicatedServer.GameAdapter;
using Survivalcraft.DedicatedServer.Hosting;
using Survivalcraft.Authoritative.Contracts;

namespace Survivalcraft.DedicatedServer;

internal static class Program {
    static int Main(string[] args) {
        if (args is ["--help" or "-h"]) {
            Console.WriteLine("Survivalcraft.DedicatedServer [--world <name>] [--data-dir <path>] [--listen-address <ipv4>] [--port <0-65535>] [--autosave-interval <seconds>]");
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
            startSession: () => DedicatedServerGameAdapter.Start(options),
            configureRuntime: () => {
                DedicatedServerGameAdapter.ConfigureRuntime(options.DataDirectory);
            });
    }
}
