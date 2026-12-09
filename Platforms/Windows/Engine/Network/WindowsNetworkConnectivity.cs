using System.Runtime.InteropServices;

namespace Engine.Platform;

static class WindowsNetworkConnectivity {
    internal static void Register() => NetworkConnectivity.SetProbe(IsAvailable);

    static bool IsAvailable() => InternetGetConnectedState(out _, 0);

    [DllImport("wininet.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool InternetGetConnectedState(out uint flags, uint reserved);
}
