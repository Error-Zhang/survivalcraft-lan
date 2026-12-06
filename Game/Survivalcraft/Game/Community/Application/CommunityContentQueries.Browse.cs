namespace Game.Community.Application {
    internal sealed partial class CommunityContentQueries {
        /// <summary>帖子列表页装配：按需拉版本目录、匹配当前版本过滤 id，再查列表。</summary>
        public async Task<CommunityPostsLoad> LoadPostsPageAsync(CommunityPostsLoadRequest request) {
            if (request == null) {
                throw new ArgumentNullException(nameof(request));
            }
            try {
                VersionListItem[] versionCatalog = request.CachedCatalog;
                Dictionary<int, string> gameVersionsById = request.CachedVersionMap;
                if ((request.LoadVersionCatalog || request.FilterToCurrentApiVersion)
                    && (versionCatalog == null || versionCatalog.Length == 0)) {
                    VersionListResponse response = await CommunityManager.LoadVersionCatalogAsync(apiClient, request.ApiBaseUrl, request.Token);
                    if (response?.Code == 200
                        && response.Data != null) {
                        versionCatalog = response.Data;
                        gameVersionsById = VersionCatalogCache.BuildGameVersionNameMap(versionCatalog);
                    }
                }
                else if (versionCatalog != null
                    && (gameVersionsById == null || gameVersionsById.Count == 0)) {
                    gameVersionsById = VersionCatalogCache.BuildGameVersionNameMap(versionCatalog);
                }
                int? matchedVersionId = null;
                if (request.FilterToCurrentApiVersion) {
                    matchedVersionId = CommunityModVersionSelector.FindBestMatch(versionCatalog, request.CurrentApiVersion)?.Id;
                    if (!matchedVersionId.HasValue) {
                        // 新目录已判定无匹配时不得回退过期缓存 id；仅当没有可用目录时才信任缓存。
                        bool hasFreshCatalog = versionCatalog != null && versionCatalog.Length > 0;
                        if (!hasFreshCatalog) {
                            matchedVersionId = request.CachedApiVersionId;
                        }
                        if (!matchedVersionId.HasValue
                            && request.ResolveApiVersionIdAsync != null) {
                            matchedVersionId = await request.ResolveApiVersionIdAsync();
                        }
                    }
                }
                CommunityApiResponse<PostsResponse> apiResult = await CommunityManager.LoadCommunityPostsAsync(
                    apiClient,
                    request.ApiBaseUrl,
                    request.Token,
                    request.Page,
                    request.FileType,
                    request.OrderType,
                    request.SearchTitle,
                    request.IgnoreOrder,
                    request.IgnoreFileType,
                    matchedVersionId
                );
                return new CommunityPostsLoad {
                    Response = apiResult.Value, VersionCatalog = versionCatalog, GameVersionsById = gameVersionsById, Error = apiResult.ErrorSummary
                };
            }
            catch (Exception ex) {
                return new CommunityPostsLoad { Error = ex.Message };
            }
        }

        /// <summary>用户主页帖子页装配：按需拉版本目录后查该用户的帖子列表。</summary>
        public async Task<CommunityUserPostsLoad> LoadUserPostsPageAsync(
            string apiBaseUrl,
            string token,
            int userId,
            int page,
            int limit,
            CommunityFileType fileType,
            bool loadVersionCatalog,
            VersionListItem[] cachedCatalog,
            Dictionary<int, string> cachedVersionMap) {
            try {
                VersionListItem[] versionCatalog = cachedCatalog;
                Dictionary<int, string> gameVersionsById = cachedVersionMap;
                if (loadVersionCatalog && (versionCatalog == null || versionCatalog.Length == 0)) {
                    VersionListResponse response = await CommunityManager.LoadVersionCatalogAsync(apiClient, apiBaseUrl, token);
                    if (response?.Code == 200
                        && response.Data != null) {
                        versionCatalog = response.Data;
                        gameVersionsById = VersionCatalogCache.BuildGameVersionNameMap(versionCatalog);
                    }
                }
                else if (versionCatalog != null
                    && (gameVersionsById == null || gameVersionsById.Count == 0)) {
                    gameVersionsById = VersionCatalogCache.BuildGameVersionNameMap(versionCatalog);
                }
                CommunityApiResponse<PostsResponse> apiResult = await CommunityManager.GetUserPostsAsync(
                    apiClient,
                    apiBaseUrl,
                    token,
                    userId,
                    page,
                    limit,
                    fileType
                );
                return new CommunityUserPostsLoad {
                    Response = apiResult.Value, VersionCatalog = versionCatalog, GameVersionsById = gameVersionsById, Error = apiResult.ErrorSummary
                };
            }
            catch (Exception ex) {
                return new CommunityUserPostsLoad { Error = ex.Message };
            }
        }
    }

    sealed class CommunityPostsLoadRequest {
        public string ApiBaseUrl { get; set; }
        public string Token { get; set; }
        public int Page { get; set; }
        public CommunityFileType FileType { get; set; }
        public CommunityOrderType OrderType { get; set; }
        public string SearchTitle { get; set; }
        public bool IgnoreOrder { get; set; }
        public bool IgnoreFileType { get; set; }
        public bool LoadVersionCatalog { get; set; }
        public bool FilterToCurrentApiVersion { get; set; }
        public string CurrentApiVersion { get; set; }
        public VersionListItem[] CachedCatalog { get; set; }
        public Dictionary<int, string> CachedVersionMap { get; set; }
        public int? CachedApiVersionId { get; set; }
        public Func<Task<int?>> ResolveApiVersionIdAsync { get; set; }
    }

    sealed class CommunityPostsLoad {
        public PostsResponse Response { get; set; }
        public VersionListItem[] VersionCatalog { get; set; }
        public Dictionary<int, string> GameVersionsById { get; set; }
        public string Error { get; set; }
    }

    sealed class CommunityUserPostsLoad {
        public PostsResponse Response { get; set; }
        public VersionListItem[] VersionCatalog { get; set; }
        public Dictionary<int, string> GameVersionsById { get; set; }
        public string Error { get; set; }
    }
}