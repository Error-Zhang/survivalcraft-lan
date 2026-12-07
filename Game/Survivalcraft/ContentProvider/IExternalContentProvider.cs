using Engine;

namespace Game {
    public interface IExternalContentProvider : IDisposable {
        string DisplayName { get; }

        bool SupportsLinks { get; }

        bool SupportsListing { get; }

        string ScreenNameForListing => null;

        bool RequiresLogin { get; }

        bool IsLoggedIn { get; }

        string Description { get; }

        bool IsLocalProvider { get; }

        string GetDirectoryPath(string path) => "/" + (path ?? string.Empty).Replace('\\', '/').Trim('/');

        string GetParentDirectory(string path) {
            string directory = GetDirectoryPath(path);
            if (directory == "/") {
                return null;
            }
            int separator = directory.LastIndexOf('/');
            return separator == 0 ? "/" : directory[..separator];
        }

        void Login(CancellableProgress progress, Action success, Action<Exception> failure);

        void Logout();

        void List(string path, CancellableProgress progress, Action<ExternalContentEntry> success, Action<Exception> failure);

        void Download(string path, CancellableProgress progress, Action<Stream> success, Action<Exception> failure);

        void Upload(string path, Stream stream, CancellableProgress progress, Action<string> success, Action<Exception> failure);

        void Link(string path, CancellableProgress progress, Action<string> success, Action<Exception> failure);
    }
}
