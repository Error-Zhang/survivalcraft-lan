using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Engine.Platform;

static class WindowsNetworkConnectivity {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => NetworkConnectivity.SetProbe(IsAvailable);
#pragma warning restore CA2255

    static bool IsAvailable() => InternetGetConnectedState(out _, 0);

    [DllImport("wininet.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool InternetGetConnectedState(out uint flags, uint reserved);
}
