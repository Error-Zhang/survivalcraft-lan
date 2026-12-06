#if BROWSER
using System.Runtime.InteropServices;

namespace Engine.Platform {
    internal static class BrowserFileSystem {
        private const string MountDirectoryName = "__root__";
        private const string MountPath = "/" + MountDirectoryName;
        private static readonly Lock s_linkedPathsLock = new();
        private static readonly HashSet<string> s_linkedPaths = new(StringComparer.Ordinal) { MountDirectoryName, "dev", "tmp" };

        internal static void Initialize() => MountOPFS(MountPath);

        // 只在首次链接某个目录时创建字符串，普通文件访问不分配路径分段。
        internal static void EnsurePathLinked(string path) {
            ReadOnlySpan<char> pathWithoutRoot = path.AsSpan().TrimStart("/\\");
            if (pathWithoutRoot.IsEmpty) {
                return;
            }
            int separatorIndex = pathWithoutRoot.IndexOfAny('/', '\\');
            ReadOnlySpan<char> root = separatorIndex >= 0 ? pathWithoutRoot[..separatorIndex] : pathWithoutRoot;

            lock (s_linkedPathsLock) {
                if (s_linkedPaths.GetAlternateLookup<ReadOnlySpan<char>>().Contains(root)) {
                    return;
                }
                string rootDirectory = root.ToString();
                string linkPath = $"/{rootDirectory}";
                string realPath = $"{MountPath}/{rootDirectory}";
                Directory.CreateDirectory(realPath);
                int result = CreateSymlink(realPath, linkPath);
                if (result != 0 && result != -17) {
                    throw new IOException($"Failed to link \"{linkPath}\" to \"{realPath}\", error code: {result}");
                }
                s_linkedPaths.Add(rootDirectory);
            }
        }

        [DllImport("wasmfsHelper", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
        private static extern int MountOPFS(string mountPath);

        [DllImport("wasmfsHelper", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
        private static extern int CreateSymlink(string target, string linkpath);
    }
}
#endif