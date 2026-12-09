using Android.App;
using Android.Content;
using Android.Net;
using Android.OS;

namespace Engine.Platform;

static class AndroidNetworkConnectivity {
    internal static void Register() => NetworkConnectivity.SetProbe(IsAvailable);

    static bool IsAvailable() {
        if (Build.VERSION.SdkInt < (BuildVersionCodes)21 || Application.Context is not { } context) {
            return true;
        }

        ConnectivityManager manager = context.GetSystemService(Context.ConnectivityService) as ConnectivityManager;
        if (manager == null) {
            return false;
        }
#pragma warning disable CA1416, CA1422
        if (Build.VERSION.SdkInt >= (BuildVersionCodes)29) {
            return manager.GetNetworkCapabilities(manager.ActiveNetwork)?.HasCapability(NetCapability.Validated) ?? false;
        }
        return manager.ActiveNetworkInfo?.IsConnected ?? false;
#pragma warning restore CA1416, CA1422
    }
}
