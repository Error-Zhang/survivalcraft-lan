namespace Game {
    /// <summary>依据整合包清单与本地资源快照判断内嵌文件和游戏资源是否可用。</summary>
    static class ModpackPresenceRules {
        public static bool IsItemInstalled(ModpackItem item, ModpackPresenceSnapshot snapshot) {
            if (item == null
                || snapshot == null) {
                return false;
            }
            ExternalContentType contentType = ModpackRules.ResolveContentType(item);
            string fileKey = ModpackModMatcher.NormalizeMatchKey(item.Filename);
            return contentType switch {
                ExternalContentType.World => snapshot.WorldKeys.Contains(fileKey),
                ExternalContentType.FurniturePack => snapshot.FurnitureKeys.Contains(fileKey),
                ExternalContentType.BlocksTexture => snapshot.TextureKeys.Contains(fileKey),
                ExternalContentType.CharacterSkin => snapshot.SkinKeys.Contains(fileKey),
                ExternalContentType.Mod => IsModDownloaded(item, snapshot, fileKey),
                _ => false
            };
        }

        public static bool IsEmbeddedItem(LocalModpackRecord record, ModpackItem item) {
            string url = item?.Url?.Trim();
            return !string.IsNullOrWhiteSpace(url)
                && !ModpackRules.IsHttpUrl(url)
                && ModpackRules.TryGetEmbeddedFile(record?.EmbeddedFiles, url, out _);
        }

        public static bool IsEmbeddedItemMissing(LocalModpackRecord record, ModpackItem item) {
            string url = item?.Url?.Trim();
            return record?.EmbeddedFiles != null
                && !string.IsNullOrWhiteSpace(url)
                && !ModpackRules.IsHttpUrl(url)
                && string.IsNullOrWhiteSpace(item.FileId)
                && !ModpackRules.TryGetEmbeddedFile(record.EmbeddedFiles, url, out _);
        }

        static bool IsModDownloaded(ModpackItem item, ModpackPresenceSnapshot snapshot, string fileKey) {
            string packageKey = ModpackModMatcher.NormalizeMatchKey(item.PackageName);
            return (!string.IsNullOrWhiteSpace(packageKey) && snapshot.ModPackageKeys.Contains(packageKey))
                || (!string.IsNullOrWhiteSpace(fileKey) && snapshot.ModFileKeys.Contains(fileKey));
        }
    }
}
