using System.Text;
using NativeFileDialogCore;

namespace Engine.Platform {
    internal static partial class PlatformFileDialogs {
        static partial void ChooseFileCore(string title, KeyValuePair<string, string[]>[] filters,
            string defaultPath, OpenFileMode mode, ref Task<(Stream, string)> pending) {
            try {
                pending = Task.FromResult(ChooseDesktopFile(title, filters, defaultPath, mode));
            }
            catch (Exception exception) {
                pending = Task.FromException<(Stream, string)>(exception);
            }
        }

        static (Stream, string) ChooseDesktopFile(string title, KeyValuePair<string, string[]>[] filters,
            string defaultPath, OpenFileMode mode) {
            DialogResult result = Dialog.FileOpenEx(FormatDesktopFilters(filters), defaultPath, title, null, null, null, Window.Handle);
            if (!result.IsOk || string.IsNullOrEmpty(result.Path)) {
                return (null, null);
            }
            try {
                FileAccess access = mode == OpenFileMode.Read ? FileAccess.Read : FileAccess.ReadWrite;
                Stream stream = File.Open(result.Path, FileMode.Open, access, FileShare.Read);
                return (stream, FileSystemPath.GetFileName(result.Path));
            }
            catch (Exception exception) {
                Log.Error($"无法打开所选文件 {result.Path}。{exception.Message}");
                return (null, result.Path);
            }
        }

        static string FormatDesktopFilters(KeyValuePair<string, string[]>[] filters) {
            if (filters == null) {
                return null;
            }
            StringBuilder result = new();
            foreach ((string name, string[] extensions) in filters) {
                if (result.Length != 0) {
                    result.Append(';');
                }
                result.Append('[').Append(name).Append('|').AppendJoin(',', extensions).Append(']');
            }
            return result.ToString();
        }
    }
}
