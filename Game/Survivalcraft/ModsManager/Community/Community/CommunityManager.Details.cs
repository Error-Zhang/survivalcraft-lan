namespace Game {
    // 帖子详情装配：详情与下载趋势并行请求。
    static partial class CommunityManager {
        public static Task<CommunityApiResponse<PostDetailResponse>> GetPostDetailAsync(CommunityApiClient apiClient,
            string apiBaseUrl,
            string token,
            int postId,
            CancellationToken cancellationToken = default) => apiClient.GetJsonResultAsync<PostDetailResponse>(
            $"{apiBaseUrl}/post/detail?id={postId}",
            token,
            cancellationToken
        );
    }
}
