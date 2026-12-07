using System.Diagnostics;
using System.Text;
using NativeFileDialogCore;

namespace Engine.Platform;

abstract class DesktopFileDialogs(string externalApplication) : IPlatformFileDialogs {
    public virtual void Initialize() { }

    public void OpenExternal(string path, string chooserTitle, string mimeType) {
        ProcessStartInfo start = new(externalApplication);
        start.ArgumentList.Add(path);
        using Process process = Process.Start(start);
    }

    public Task<(Stream, string)> ChooseFileAsync(string title, KeyValuePair<string, string[]>[] filters,
        string defaultPath, OpenFileMode mode) {
        try {
            return Task.FromResult(ChooseDesktopFile(title, filters, defaultPath, mode));
        }
        catch (Exception exception) {
            return Task.FromException<(Stream, string)>(exception);
        }
    }

    (Stream, string) ChooseDesktopFile(string title, KeyValuePair<string, string[]>[] filters,
        string defaultPath, OpenFileMode mode) {
        DialogResult result = Dialog.FileOpenEx(FormatDesktopFilters(filters), defaultPath, title, null, null, null, Window.Handle);
        if (!result.IsOk || string.IsNullOrEmpty(result.Path)) {
            return (null, null);
        }
        try {
            FileAccess access = mode == OpenFileMode.Read ? FileAccess.Read : FileAccess.ReadWrite;
            Stream stream = File.Open(result.Path, FileMode.Open, access, FileShare.Read);
            return (stream, Storage.GetFileName(result.Path));
        }
        catch (Exception exception) {
            Log.Error($"无法打开所选文件 {result.Path}。{exception.Message}");
            return (null, result.Path);
        }
    }

    protected virtual string FormatExtension(string extension) => extension;

    string FormatDesktopFilters(KeyValuePair<string, string[]>[] filters) {
        if (filters == null) {
            return null;
        }
        StringBuilder result = new();
        foreach ((string name, string[] extensions) in filters) {
            if (result.Length != 0) {
                result.Append(';');
            }
            result.Append('[').Append(name).Append('|').AppendJoin(',', extensions.Select(FormatExtension)).Append(']');
        }
        return result.ToString();
    }
}
