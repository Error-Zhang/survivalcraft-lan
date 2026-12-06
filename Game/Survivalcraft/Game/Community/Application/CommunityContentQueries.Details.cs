namespace Game.Community.Application {
    internal sealed partial class CommunityContentQueries {
        public async Task<CommunityPostDetailLoad> LoadPostDetailAsync(
            string apiBaseUrl,
            string token,
            int postId,
            bool includeStats = false) {
            try {
                // 帖子详情与下载趋势相互独立，并行发出。
                Task<CommunityApiResponse<PostDetailResponse>> detailTask = CommunityManager.GetPostDetailAsync(apiClient, apiBaseUrl, token, postId);
                Task<(PostDownloadTrendResponse Stats, string Error)> statsTask = includeStats
                    ? CommunityManager.GetPostDownloadTrendAsync(apiClient, apiBaseUrl, postId)
                    : Task.FromResult<(PostDownloadTrendResponse, string)>((null, null));
                await Task.WhenAll(detailTask, statsTask);
                CommunityApiResponse<PostDetailResponse> apiResult = detailTask.Result;
                (PostDownloadTrendResponse stats, string statsError) = statsTask.Result;
                return new CommunityPostDetailLoad {
                    Response = apiResult.Value, Stats = stats, StatsError = statsError, Error = apiResult.ErrorSummary
                };
            }
            catch (Exception ex) {
                return new CommunityPostDetailLoad { Error = ex.Message };
            }
        }
    }

    sealed class CommunityPostDetailLoad {
        public PostDetailResponse Response { get; set; }
        public PostDownloadTrendResponse Stats { get; set; }
        public string StatsError { get; set; }
        public string Error { get; set; }
    }
}