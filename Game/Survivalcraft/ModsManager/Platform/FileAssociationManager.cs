using Engine;
using Engine.Platform;

namespace Game;

public static class FileAssociationManager {
    const string fName = "FileAssociationManager";
    static readonly string[] m_supportedExtensions = [".scworld", ".scbtex", ".scskin", ".scfpack", ".scmod"];
    static readonly Lock m_registrationLock = new();

    static string ProgIdPrefix => $"SurvivalcraftApi_{ModsManager.ShortAPIVersionString}";

    static string FriendlyAppName =>
        $"{LanguageControl.Get("Usual", "gameName")} {ModsManager.ShortGameVersion} - API {ModsManager.APIVersionString}";

    public static void Initialize() {
        if (FileAssociations.IsSupported && SettingsManager.FileAssociationEnabled) {
            _ = Task.Run(() => {
                lock (m_registrationLock) {
                    // 手动关掉设置后，尚未运行的启动任务不应重新注册。
                    if (SettingsManager.FileAssociationEnabled && !IsRegistered()) {
                        Register();
                    }
                }
            });
        }
    }

    public static bool Register() {
        if (!FileAssociations.IsSupported) {
            return true;
        }
        lock (m_registrationLock) {
            try {
                var fileTypes = new FileAssociationType[m_supportedExtensions.Length];
                for (int i = 0; i < fileTypes.Length; i++) {
                    string extension = m_supportedExtensions[i];
                    fileTypes[i] = new FileAssociationType(
                        extension,
                        LanguageControl.Get(out _, LanguageControl.englishJsonNode, fName, "ExtensionDescription", extension),
                        LanguageControl.Get(fName, "ExtensionDescription", extension)
                    );
                }
                FileAssociations.Register(ProgIdPrefix, FriendlyAppName, fileTypes);
            }
            catch (Exception exception) {
                Log.Error($"{LanguageControl.Get(fName, "5")}\n{exception.Message}");
                return false;
            }
            Log.Information(LanguageControl.Get(fName, "6"));
        }
        return true;
    }

    public static void Unregister() {
        if (!FileAssociations.IsSupported) {
            return;
        }
        lock (m_registrationLock) {
            try {
                FileAssociations.Unregister(ProgIdPrefix, m_supportedExtensions);
            }
            catch (Exception exception) {
                Log.Error($"{LanguageControl.Get(fName, "7")}\n{exception.Message}");
                return;
            }
            Log.Information(LanguageControl.Get(fName, "8"));
        }
    }

    public static bool IsRegistered() {
        if (!FileAssociations.IsSupported) {
            return true;
        }
        lock (m_registrationLock) {
            try {
                return FileAssociations.IsRegistered(ProgIdPrefix, FriendlyAppName, m_supportedExtensions);
            }
            catch {
                return false;
            }
        }
    }
}
