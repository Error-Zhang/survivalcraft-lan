using System.Runtime.CompilerServices;

namespace Engine.Platform;

sealed class IosFileDialogs : IPlatformFileDialogs {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => PlatformFileDialogs.SetHost(new IosFileDialogs());
#pragma warning restore CA2255

    public Task<(Stream, string)> ChooseFileAsync(string title, KeyValuePair<string, string[]>[] filters,
        string defaultPath, OpenFileMode mode) =>
        Task.FromException<(Stream, string)>(new PlatformNotSupportedException("当前 iOS 宿主未提供文件选择器。"));
}