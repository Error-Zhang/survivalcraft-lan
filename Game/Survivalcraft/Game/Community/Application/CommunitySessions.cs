using System.Globalization;
using System.Security.Cryptography;
using Engine;

namespace Game.Community.Application {
    internal interface ICommunitySessionStore {
        LoginData Load(string apiBaseUrl);
        Exception TrySave(string apiBaseUrl, string token, UserData user);
        Exception TryDelete(string apiBaseUrl);
    }

    internal sealed class CommunitySessions(CommunityAuthClient authClient, ICommunitySessionStore sessionStore) {
        internal static CommunitySessions Default { get; } = new(new CommunityAuthClient(HttpClientProvider.Community), new AuthenticationSessionStore());

        // 内存会话表：归一化地址 → 该服登录数据。任意时刻只有当前地址是活跃上下文。
        readonly Dictionary<string, LoginData> m_sessions = new(StringComparer.OrdinalIgnoreCase);

        // 每 URL 每进程只读一次盘（含查空结果）。
        readonly HashSet<string> m_sessionLoadAttempted = new(StringComparer.OrdinalIgnoreCase);

        internal LoginData Get(string apiBaseUrl) => m_sessions.GetValueOrDefault(apiBaseUrl);

        internal Task<LoginResponse> AuthenticateAsync(string apiBaseUrl, string account, string password, CancellationToken cancellationToken) =>
            authClient.LoginAsync(apiBaseUrl, account, password, cancellationToken);

        internal Task<bool> LogoutAsync(string apiBaseUrl, LoginData session) {
            Task<bool> logout = authClient.LogoutAsync(apiBaseUrl, session.Token);
            m_sessions.Remove(apiBaseUrl);
            return logout;
        }

        internal void RecordLogin(string apiBaseUrl, LoginData data) {
            m_sessionLoadAttempted.Add(apiBaseUrl);
            m_sessions[apiBaseUrl] = new LoginData { Token = data.Token, User = data.User };
        }

        internal void CompleteLogout(string apiBaseUrl) {
            if (!m_sessions.ContainsKey(apiBaseUrl)) {
                DeleteStoredSession(apiBaseUrl);
            }
        }

        internal string Expire(string token) {
            foreach ((string apiBaseUrl, LoginData session) in m_sessions) {
                if (string.Equals(session.Token, token, StringComparison.Ordinal)) {
                    m_sessions.Remove(apiBaseUrl);
                    DeleteStoredSession(apiBaseUrl);
                    return apiBaseUrl;
                }
            }
            return null;
        }

        internal bool Restore(string apiBaseUrl) {
            if (!m_sessionLoadAttempted.Add(apiBaseUrl)) {
                return false;
            }
            try {
                LoginData data = sessionStore.Load(apiBaseUrl);
                if (data != null
                    && !string.IsNullOrEmpty(data.Token)
                    && data.User != null) {
                    m_sessions[apiBaseUrl] = data;
                    return true;
                }
            }
            catch (PlatformNotSupportedException ex) {
                Log.Warning(
                    string.Format(CultureInfo.InvariantCulture, LanguageControl.Get("AuthSessionManager", "ClearedUnreadableCredentials"), ex.Message)
                );
                sessionStore.TryDelete(apiBaseUrl);
            }
            catch (CryptographicException) {
                Log.Information(LanguageControl.Get("AuthSessionManager", "CredentialDecryptionFailedClearedOld"));
                sessionStore.TryDelete(apiBaseUrl);
            }
            catch (Exception ex) {
                Log.Error(
                    string.Format(CultureInfo.InvariantCulture, LanguageControl.Get("AuthSessionManager", "LoadCredentialsFailed"), ex.Message)
                );
            }
            return false;
        }

        internal void Save(string apiBaseUrl) {
            LoginData session = Get(CommunityServerManager.NormalizeApiBaseUrl(apiBaseUrl));
            if (session == null) {
                return;
            }
            try {
                Exception error = sessionStore.TrySave(apiBaseUrl, session.Token, session.User);
                if (error != null) {
                    throw error;
                }
            }
            catch (PlatformNotSupportedException ex) {
                try {
                    sessionStore.TryDelete(apiBaseUrl);
                }
                catch {
                    // ignored
                }
                Log.Warning($"Saving community login credentials is not supported on this platform: {ex.Message}");
            }
            catch (Exception ex) {
                Log.Error(
                    string.Format(CultureInfo.InvariantCulture, LanguageControl.Get("AuthSessionManager", "SaveCredentialsFailed"), ex.Message)
                );
            }
        }

        void DeleteStoredSession(string apiBaseUrl) {
            try {
                Exception error = sessionStore.TryDelete(apiBaseUrl);
                if (error != null) {
                    throw error;
                }
            }
            catch (Exception ex) {
                Log.Error(
                    string.Format(CultureInfo.InvariantCulture, LanguageControl.Get("AuthSessionManager", "DeleteCredentialFileFailed"), ex.Message)
                );
            }
        }
    }
}
