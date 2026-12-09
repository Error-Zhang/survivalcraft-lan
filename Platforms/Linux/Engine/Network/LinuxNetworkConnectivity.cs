using System.Net.NetworkInformation;

namespace Engine.Platform;

static class LinuxNetworkConnectivity {
    internal static void Register() => NetworkConnectivity.SetProbe(NetworkInterface.GetIsNetworkAvailable);
}
