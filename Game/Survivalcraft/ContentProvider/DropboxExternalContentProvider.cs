using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Engine;
using Game.IContentReader;

namespace Game {
    public class DropboxExternalContentProvider : IExternalContentProvider {
        sealed class LoginProcessData(Action success, Action<Exception> failure) {
            public Action Success { get; } = success;
            public Action<Exception> Failure { get; } = failure;
            public CancellationTokenRegistration CancellationRegistration;
        }

        public const string m_appKey = "1unnzwkb8igx70k";
        public const string m_appSecret = "3i5u3j3141php7u";
        public const string m_redirectUri = "com.candyrufusgames.survivalcraft2://redirect";
        public const string fName = "DropboxExternalContentProvider";

        static readonly Uri m_loginRedirect = new(m_redirectUri);
        LoginProcessData m_loginProcessData;

        public string DisplayName => "Dropbox";

        public string Description => LanguageControl.Get(fName, IsLoggedIn ? "1" : "2");

        public bool SupportsListing => true;

        public bool SupportsLinks => true;

        public bool RequiresLogin => true;

        public bool IsLocalProvider => false;

        public bool IsLoggedIn => !string.IsNullOrEmpty(SettingsManager.DropboxAccessToken);

        public DropboxExternalContentProvider() => Program.HandleUri += HandleUri;

        public void Dispose() {
            Program.HandleUri -= HandleUri;
            LoginProcessData login = m_loginProcessData;
            m_loginProcessData = null;
            login?.CancellationRegistration.Dispose();
        }

        public void Login(CancellableProgress progress, Action success, Action<Exception> failure) {
            if (m_loginProcessData != null) {
                failure?.Invoke(new InvalidOperationException(LanguageControl.Get(fName, "3")));
                return;
            }
            if (!WebManager.IsInternetConnectionAvailable()) {
                failure?.Invoke(new InvalidOperationException(LanguageControl.Get(fName, "4")));
                return;
            }

            LoginProcessData login = new(success, failure);
            m_loginProcessData = login;
            login.CancellationRegistration = progress?.CancellationToken.Register(() =>
                Dispatcher.Dispatch(() => CompleteLogin(login, false, null))) ?? default;
            if (!ReferenceEquals(m_loginProcessData, login)) {
                login.CancellationRegistration.Dispose();
                return;
            }
            try {
                Logout();
                LoginLaunchBrowser();
            }
            catch (Exception error) {
                CompleteLogin(login, false, error);
            }
        }

        void CompleteLogin(LoginProcessData login, bool succeeded, Exception error) {
            if (!ReferenceEquals(m_loginProcessData, login)) {
                return;
            }
            m_loginProcessData = null;
            login.CancellationRegistration.Dispose();
            if (succeeded) {
                login.Success?.Invoke();
            }
            else {
                login.Failure?.Invoke(error);
            }
        }

        public void Logout() {
            SettingsManager.DropboxAccessToken = string.Empty;
        }

        public void List(string path, CancellableProgress progress, Action<ExternalContentEntry> success, Action<Exception> failure) {
            try {
                VerifyLoggedIn();
                Dictionary<string, string> dictionary = new() {
                    { "Authorization", $"Bearer {SettingsManager.DropboxAccessToken}" }, { "Content-Type", "application/json" }
                };
                JsonObject jsonObject = new() {
                    { "path", NormalizePath(path) },
                    { "recursive", false },
                    { "include_media_info", false },
                    { "include_deleted", false },
                    { "include_has_explicit_shared_members", false }
                };
                MemoryStream data = new(Encoding.UTF8.GetBytes(jsonObject.ToJsonString()));
                WebManager.Post(
                    "https://api.dropboxapi.com/2/files/list_folder",
                    null,
                    dictionary,
                    data,
                    progress,
                    delegate (byte[] result) {
                        try {
                            success(JsonElementToEntry(JsonDocument.Parse(result, JsonDocumentReader.DefaultJsonOptions).RootElement));
                        }
                        catch (Exception obj2) {
                            failure(obj2);
                        }
                    },
                    delegate (Exception error) { failure(error); }
                );
            }
            catch (Exception obj) {
                failure(obj);
            }
        }

        public void Download(string path, CancellableProgress progress, Action<Stream> success, Action<Exception> failure) {
            try {
                VerifyLoggedIn();
                JsonObject jsonObject = new() { { "path", NormalizePath(path) } };
                Dictionary<string, string> dictionary = new() {
                    { "Authorization", $"Bearer {SettingsManager.DropboxAccessToken}" }, { "Dropbox-API-Arg", jsonObject.ToJsonString() }
                };
                WebManager.Get(
                    "https://content.dropboxapi.com/2/files/download",
                    null,
                    dictionary,
                    progress,
                    delegate (byte[] result) { success(new MemoryStream(result)); },
                    delegate (Exception error) { failure(error); }
                );
            }
            catch (Exception obj) {
                failure(obj);
            }
        }

        public void Upload(string path, Stream stream, CancellableProgress progress, Action<string> success, Action<Exception> failure) {
            try {
                VerifyLoggedIn();
                JsonObject jsonObject = new() { { "path", NormalizePath(path) }, { "mode", "add" }, { "autorename", true }, { "mute", false } };
                Dictionary<string, string> dictionary = new() {
                    { "Authorization", $"Bearer {SettingsManager.DropboxAccessToken}" },
                    { "Content-Type", "application/octet-stream" },
                    { "Dropbox-API-Arg", jsonObject.ToJsonString() }
                };
                WebManager.Post(
                    "https://content.dropboxapi.com/2/files/upload",
                    null,
                    dictionary,
                    stream,
                    progress,
                    delegate { success(null); },
                    delegate (Exception error) { failure(error); }
                );
            }
            catch (Exception obj) {
                failure(obj);
            }
        }

        public void Link(string path, CancellableProgress progress, Action<string> success, Action<Exception> failure) {
            try {
                VerifyLoggedIn();
                Dictionary<string, string> dictionary = new() {
                    { "Authorization", $"Bearer {SettingsManager.DropboxAccessToken}" }, { "Content-Type", "application/json" }
                };
                JsonObject jsonObject = new() { { "path", NormalizePath(path) }, { "short_url", false } };
                MemoryStream data = new(Encoding.UTF8.GetBytes(jsonObject.ToJsonString()));
                WebManager.Post(
                    "https://api.dropboxapi.com/2/sharing/create_shared_link",
                    null,
                    dictionary,
                    data,
                    progress,
                    delegate (byte[] result) {
                        try {
                            success(JsonElementToLinkAddress(JsonDocument.Parse(result, JsonDocumentReader.DefaultJsonOptions).RootElement));
                        }
                        catch (Exception obj2) {
                            failure(obj2);
                        }
                    },
                    delegate (Exception error) { failure(error); }
                );
            }
            catch (Exception obj) {
                failure(obj);
            }
        }

        static void LoginLaunchBrowser() {
            Dictionary<string, string> parameters = new() {
                { "response_type", "token" },
                { "client_id", m_appKey },
                { "redirect_uri", m_redirectUri }
            };
            WebBrowserManager.LaunchBrowser($"https://www.dropbox.com/oauth2/authorize?{WebManager.UrlParametersToString(parameters)}");
        }

        public void HandleUri(Uri uri) {
            LoginProcessData login = m_loginProcessData;
            if (login == null || uri == null || !uri.IsAbsoluteUri
                || Uri.Compare(uri, m_loginRedirect, UriComponents.SchemeAndServer | UriComponents.Path,
                    UriFormat.SafeUnescaped, StringComparison.OrdinalIgnoreCase) != 0) {
                return;
            }

            try {
                Dictionary<string, string> parameters = WebManager.UrlParametersFromString(uri.Fragment.TrimStart('#'));
                if (!parameters.TryGetValue("access_token", out string token)) {
                    throw new InvalidOperationException(parameters.GetValueOrDefault("error") ?? LanguageControl.Get(fName, "6"));
                }
                SettingsManager.DropboxAccessToken = token;
            }
            catch (Exception error) {
                CompleteLogin(login, false, error);
                return;
            }
            CompleteLogin(login, true, null);
        }

        public void VerifyLoggedIn() {
            if (!IsLoggedIn) {
                throw new InvalidOperationException(LanguageControl.Get(fName, "7"));
            }
        }

        public static ExternalContentEntry JsonElementToEntry(JsonElement jsonElement) {
            ExternalContentEntry externalContentEntry = new();
            if (jsonElement.TryGetProperty("entries", out JsonElement entries)) {
                foreach (JsonProperty item in entries.EnumerateObject()) {
                    ExternalContentEntry externalContentEntry2 = new() { Path = item.Value.GetProperty("path_display").GetString() };
                    externalContentEntry2.Type = item.Value.GetProperty(".tag").GetString() == "folder"
                        ? ExternalContentType.Directory
                        : ExternalContentManager.ExtensionToType(Storage.GetExtension(externalContentEntry2.Path));
                    if (externalContentEntry2.Type != ExternalContentType.Directory) {
                        externalContentEntry2.Time = item.Value.TryGetProperty("server_modified", out JsonElement server_modified)
                            ? DateTime.Parse(server_modified.GetString(), CultureInfo.InvariantCulture)
                            : new DateTime(2000, 1, 1);
                        externalContentEntry2.Size = item.Value.TryGetProperty("size", out JsonElement size) ? size.GetInt64() : 0;
                    }
                    externalContentEntry.ChildEntries.Add(externalContentEntry2);
                }
            }
            return externalContentEntry;
        }

        public static string JsonElementToLinkAddress(JsonElement jsonElement) {
            if (jsonElement.TryGetProperty("url", out JsonElement url)) {
                return $"{url.GetString().Replace("www.dropbox.", "dl.dropbox.").Replace("?dl=0", "")}?dl=1";
            }
            throw new InvalidOperationException(LanguageControl.Get(fName, "8"));
        }

        public static string NormalizePath(string path) {
            if (path == "/") {
                return string.Empty;
            }
            if (path.Length > 0
                && path[0] != '/') {
                return $"/{path}";
            }
            return path;
        }
    }
}
