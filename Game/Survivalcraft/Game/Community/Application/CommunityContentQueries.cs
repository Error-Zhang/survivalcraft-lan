namespace Game.Community.Application {
    internal sealed partial class CommunityContentQueries(CommunityApiClient apiClient) {
        internal static CommunityContentQueries Default { get; } = new(CommunityManager.ApiClient);
    }
}
