using Android.App;
using Android.Content;
using Android.OS;
using Engine;
using Game;

namespace SC4Android;

#pragma warning disable CA1416
sealed class AndroidGamePlatformUi : IGameScreenshotPublisher {
    internal static void Register() {
        GamePlatformUi.ScreenshotPublisher = new AndroidGamePlatformUi();
        GamePlatformUi.ConfirmLoadingExit = ConfirmLoadingExit;
        ExternalContentManager.SetLocalProvider(
            static () => new AndroidSdCardExternalContentProvider(),
            AndroidSdCardExternalContentProvider.GetInitialDirectory);
    }

    public bool IsSupported => SupportsNativeUi;
    public string OutputDirectory => ModsManager.ScreenCapturePath;

    static bool SupportsNativeUi => Build.VERSION.SdkInt >= (BuildVersionCodes)21;

    public void Publish(string path) {
        using Intent intent = new("android.intent.action.MEDIA_SCANNER_SCAN_FILE");
        using Java.IO.File file = new(Storage.GetSystemPath(path));
        using Android.Net.Uri uri = Android.Net.Uri.FromFile(file);
        intent.SetData(uri);
        EngineActivity.Current.SendBroadcast(intent);
    }

    static void ConfirmLoadingExit(Action quit) {
        if (!SupportsNativeUi) {
            quit();
            return;
        }

        EngineActivity activity = EngineActivity.Current;
        activity.RunOnUiThread(() => {
            using AlertDialog.Builder builder = new(activity);
            builder.SetMessage("Exit 退出?")
                .SetPositiveButton("Yes 是", (_, _) => quit())
                .SetNegativeButton("No 否", (_, _) => { })
                .Show();
        });
    }
}
#pragma warning restore CA1416
