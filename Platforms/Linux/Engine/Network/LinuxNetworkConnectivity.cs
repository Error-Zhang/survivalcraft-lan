using System.Net.NetworkInformation;
using System.Runtime.CompilerServices;

namespace Engine.Platform;

static class LinuxNetworkConnectivity {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => NetworkConnectivity.SetProbe(NetworkInterface.GetIsNetworkAvailable);
#pragma warning restore CA2255
}
