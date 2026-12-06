using System.Globalization;

namespace Game.Community.Application {
    internal sealed class CommunityReviews(LocalModPostResolver postResolver, CommunityApiClient apiClient) {
        internal static CommunityReviews Default { get; } = new(LocalModPostResolver.Instance, CommunityManager.ApiClient);

        /// <summary>
        /// 通过缓存或本地文件信息定位社区帖子，再提交评分。
        /// </summary>
        internal async Task<LocalResourceScoreResult> SubmitAsync(LocalResourceScoreRequest request,
            CancellationToken cancellationToken = default) {
            if (request == null) {
                throw new ArgumentNullException(nameof(request));
            }
            try {
                int postId = request.CachedPostId > 0
                    ? request.CachedPostId
                    : await postResolver.ResolvePostIdAsync(
                        request.ApiBaseUrl,
                        request.Token,
                        request.FileName,
                        request.PackageName,
                        cancellationToken
                    );
                if (postId <= 0) {
                    return new LocalResourceScoreResult {
                        ResourceKey = request.ResourceKey,
                        Error = string.Format(
                            CultureInfo.InvariantCulture,
                            LanguageControl.Get("LocalModNetworkManager", "CannotFindPublishedPostByFileName"),
                            request.FileName
                        )
                    };
                }
                await CommunityManager.SubmitScoreAsync(
                    apiClient,
                    new CommunityScoreRequest {
                        ApiBaseUrl = request.ApiBaseUrl,
                        Token = request.Token,
                        PostId = postId,
                        Rating = request.Rating,
                        Content = request.Content,
                        PlaySeconds = request.PlaySeconds,
                        Platform = request.Platform,
                        GameVersion = request.GameVersion
                    },
                    cancellationToken
                );
                return new LocalResourceScoreResult {
                    ResourceKey = request.ResourceKey,
                    PostId = postId,
                    Rating = request.Rating,
                    Content = request.Content ?? string.Empty,
                    SuccessToastMessage = request.SuccessToastMessage
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                // 用户取消：传播，不上报为查询错误。
                throw;
            }
            catch (Exception ex) {
                return new LocalResourceScoreResult { ResourceKey = request.ResourceKey, Error = ex.Message };
            }
        }
    }
}
