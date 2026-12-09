using Engine;

namespace Game;

/// <summary>
/// 分发数据驱动设置的界面通知和模组 Loader 回调。
/// </summary>
internal sealed class ModSettingsNotifications
{
    const string FeatureName = "ModSettingsManager";

    public event Action<string, object> SettingChanged;

    public void Notify(string key, object value)
    {
        NotifySubscribers(key, value);
        NotifyModLoaders(key, value);
    }

    void NotifySubscribers(string key, object value)
    {
        if (SettingChanged == null)
        {
            return;
        }

        foreach (Delegate subscriber in SettingChanged.GetInvocationList())
        {
            try
            {
                ((Action<string, object>)subscriber)(key, value);
            }
            catch (Exception error)
            {
                if (!LanguageControl.TryGet(out string message, FeatureName, "12"))
                {
                    message = "SettingChanged subscriber error: {0}";
                }
                Log.Error("[ModSettings] " + string.Format(message, error.Message));
            }
        }
    }

    static void NotifyModLoaders(string key, object value)
    {
        int separator = key.IndexOf('/');
        if (separator <= 0 || separator == key.Length - 1)
        {
            return;
        }

        string packageName = key[..separator];
        string[] subPath = key[(separator + 1)..].Split('/');
        if (!ModsManager.PackageNameToModEntity.TryGetValue(packageName, out ModEntity entity))
        {
            return;
        }

        foreach (ModLoader loader in entity.Loaders)
        {
            try
            {
                loader.OnModSettingChanged(subPath, value);
            }
            catch (Exception error)
            {
                if (!LanguageControl.TryGet(out string message, FeatureName, "10"))
                {
                    message = "OnSettingChanged error, loader={0}: {1}";
                }
                Log.Error("[ModSettings] " + string.Format(message, loader.GetType().Name, error.Message));
            }
        }
    }
}
