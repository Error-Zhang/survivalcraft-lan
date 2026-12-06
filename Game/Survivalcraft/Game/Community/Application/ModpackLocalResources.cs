using Engine;

namespace Game.Community.Application {
    internal static class ModpackLocalResources {
        /// <summary>启用条目总数与其中已在本机落地的数量（详情页/列表行统计）。</summary>
        public static (int DownloadedCount, int TotalCount) GetDownloadCounts(LocalModpackRecord record, ModpackPresenceSnapshot snapshot) {
            if (record?.Manifest?.Items == null
                || record.Manifest.Items.Length == 0) {
                return (0, 0);
            }
            int totalCount = 0;
            int downloadedCount = 0;
            foreach (ModpackItem item in record.Manifest.Items) {
                if (item is not { IsEnabled: true }) {
                    continue;
                }
                totalCount++;
                if (IsItemDownloaded(item, snapshot, record)) {
                    downloadedCount++;
                }
            }
            return (downloadedCount, totalCount);
        }

        public static IReadOnlyList<ModpackItem> GetEmbeddedItems(LocalModpackRecord record, ModpackPresenceSnapshot snapshot) {
            // 自定义文件即使已存在也要重新应用；覆盖前会保存快照，关闭整合包时恢复。
            return [.. (record?.Manifest?.Items ?? [])
                .Where(item => item != null && item.IsEnabled && ModpackPresenceRules.IsEmbeddedItem(record, item))
                .Where(item => ModpackRules.IsCustomDataFile(item) || !IsItemInstalled(item, snapshot))];
        }

        public static bool IsItemDownloaded(ModpackItem item, ModpackPresenceSnapshot snapshot, LocalModpackRecord record = null) {
            if (item == null) {
                return false;
            }

            // ZIP 整合包中的相对路径资源已经随整合包落盘，应当显示为已下载；
            // 真正启用时再从压缩包导入目标目录，避免详情页把内嵌文件误判成网络缺失项。
            return ModpackPresenceRules.IsEmbeddedItem(record, item) || IsItemInstalled(item, snapshot);
        }

        public static bool IsItemInstalled(ModpackItem item, ModpackPresenceSnapshot snapshot) =>
            snapshot != null
            && (ModpackPresenceRules.IsItemInstalled(item, snapshot)
                || (ModpackRules.IsCustomDataFile(item) && ModpackDataFiles.IsPresent(item)));

        /// <summary>已下载条目的本地落地文件名；未落地返回 false（详情页列表展示回退显示名）。</summary>
        public static bool TryGetDownloadedFileName(ModpackItem item, ModpackPresenceSnapshot snapshot, out string fileName) {
            fileName = null;
            if (item == null
                || snapshot == null) {
                return false;
            }
            if (ModpackRules.ResolveContentType(item) == ExternalContentType.Mod) {
                string packageKey = ModpackModMatcher.NormalizeMatchKey(item.PackageName);
                if (!string.IsNullOrWhiteSpace(packageKey)
                    && snapshot.ModPackageFileNames.TryGetValue(packageKey, out fileName)
                    && !string.IsNullOrWhiteSpace(fileName)) {
                    return true;
                }
            }
            string itemFileKey = ModpackModMatcher.NormalizeMatchKey(item.Filename);
            if (!string.IsNullOrWhiteSpace(itemFileKey)) {
                KeyValuePair<string, string> fileNameMatch = snapshot.LocalFileNames.FirstOrDefault(pair => string.Equals(
                        pair.Key,
                        itemFileKey,
                        StringComparison.OrdinalIgnoreCase
                    )
                );
                if (!string.IsNullOrWhiteSpace(fileNameMatch.Value)) {
                    fileName = fileNameMatch.Value;
                    return true;
                }
            }
            if (ModpackRules.IsCustomDataFile(item)
                && ModpackDataFiles.IsPresent(item)) {
                try {
                    fileName = Storage.GetFileName(ModpackDataFiles.ResolveTargetPath(item));
                    return !string.IsNullOrWhiteSpace(fileName);
                }
                catch {
                    // 探测性质：目标路径解析失败即视为不在场，走默认分支。
                }
            }
            return false;
        }
    }
}
