using System.Globalization;
using System.Text.Json;

namespace Game {
    // 帖子列表查询：社区列表页、用户主页帖子与下载趋势端点。
    static partial class CommunityManager {
        public static Task<CommunityApiResponse<PostsResponse>> LoadCommunityPostsAsync(CommunityApiClient apiClient,
            string apiBaseUrl,
            string token,
            int page,
            CommunityFileType fileType,
            CommunityOrderType orderType,
            string searchTitle,
            bool ignoreOrder,
            bool ignoreFileType,
            int? gameVersionId,
            CancellationToken cancellationToken = default) {
            List<string> queryParts = PostQueryBuilder.BuildCommunityQueryParts(page, fileType, orderType, searchTitle, ignoreOrder, ignoreFileType);
            if (gameVersionId.HasValue) {
                queryParts.Add($"gameVersionIds={gameVersionId.Value}");
            }
            return apiClient.GetJsonResultAsync<PostsResponse>($"{apiBaseUrl}/post/list?{string.Join("&", queryParts)}", token, cancellationToken);
        }

        public static Task<CommunityApiResponse<PostsResponse>> GetUserPostsAsync(CommunityApiClient apiClient,
            string apiBaseUrl,
            string token,
            int userId,
            int page,
            int limit,
            CommunityFileType fileType,
            CancellationToken cancellationToken = default) => apiClient.GetJsonResultAsync<PostsResponse>(
            $"{apiBaseUrl}/user/posts?userId={userId}&type=2&page={Math.Max(page, 1)}&limit={limit}&fileTypes={(int)fileType}",
            token,
            cancellationToken
        );

        public static async Task<(PostDownloadTrendResponse Stats, string Error)> GetPostDownloadTrendAsync(CommunityApiClient apiClient,
            string apiBaseUrl,
            int postId,
            CancellationToken cancellationToken = default) {
            try {
                CommunityApiResponse<PostDownloadTrendResponse> result = await apiClient.GetJsonResultAsync<PostDownloadTrendResponse>(
                    $"{apiBaseUrl}/public-stats/post-downloads/trend?postId={postId}&granularity=day",
                    null,
                    cancellationToken
                );
                if (!result.IsSuccessStatusCode) {
                    return (null, result.ErrorSummary);
                }

                // 端点历史上有两种响应体：直接的 {post,...} 与 {code,data,msg} 包裹。
                // 以顶层是否含 "code" 属性区分，避免直接格式的空 post 被误读为包裹错误码；
                // 包裹非成功码显式报错，不再被"暂无数据"文案隐藏失败。
                PostDownloadTrendResponse stats = result.Value;
                if (stats?.Post == null
                    && HasTopLevelCodeProperty(result.Body)) {
                    PostDownloadTrendApiResponse wrapped = JsonSerializer.Deserialize<PostDownloadTrendApiResponse>(result.Body);
                    if (wrapped != null
                        && wrapped.Code != 200) {
                        return (null,
                            string.IsNullOrWhiteSpace(wrapped.Msg)
                                ? string.Format(
                                    CultureInfo.InvariantCulture,
                                    LanguageControl.Get("CommunityManager", "DownloadTrendsResponseMalformed"),
                                    wrapped.Code
                                )
                                : wrapped.Msg);
                    }
                    stats = wrapped?.Data;
                }
                return stats?.Post == null ? (null, LanguageControl.Get("CommunityManager", "NoStats")) : (stats, null);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                // 用户取消：传播；超时 OCE 不满足 when，仍按错误结果返回。
                throw;
            }
            catch (Exception ex) {
                return (null, ex.Message);
            }
        }

        static bool HasTopLevelCodeProperty(string body) {
            if (string.IsNullOrWhiteSpace(body)) {
                return false;
            }
            try {
                using JsonDocument document = JsonDocument.Parse(body);
                return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("code", out _);
            }
            catch (JsonException) {
                return false;
            }
        }
    }
}
