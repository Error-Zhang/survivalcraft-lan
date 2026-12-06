using Engine;

namespace Game.Community.Application {
    internal sealed class CommunityUploads(CommunityUploadClient uploadClient) {
        internal static CommunityUploads Default { get; } = new(new CommunityUploadClient(HttpClientProvider.Upload));

        internal async Task<string> UploadAsync(string apiBaseUrl, string token, string path, Stream stream,
            Action<float> reportProgress, CancellationToken cancellationToken) {
            string fileName = Storage.GetFileName(path ?? string.Empty);
            if (string.IsNullOrWhiteSpace(fileName)) {
                throw new InvalidOperationException(LanguageControl.Get("ChineseCommunityExternalContentProvider", "CannotFindLocalFile"));
            }
            ExternalContentType externalType = ExternalContentManager.ExtensionToType(Storage.GetExtension(fileName).ToLower());
            CommunityFileType fileType = CommunityFileTypes.FromUploadableExternal(externalType);
            string saveKey = CommunityUploadFileNaming.MakeSaveKey(fileName, DateTime.UtcNow);

            // 凭证与登记请求使用短超时。文件上传使用调用方的取消令牌。
            using CancellationTokenSource credentialsTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            credentialsTimeout.CancelAfter(TimeSpan.FromSeconds(30));
            UpyunCredentials credentials = await uploadClient.GetUpyunCredentialsAsync(
                apiBaseUrl, token, saveKey, fileType, credentialsTimeout.Token);
            string uploadedUrl = await uploadClient.UploadToUpyunAsync(credentials, stream, fileName, reportProgress, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            using CancellationTokenSource registrationTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            registrationTimeout.CancelAfter(TimeSpan.FromSeconds(30));
            UploadFileData registration = await uploadClient.RegisterUploadedFileAsync(
                apiBaseUrl, token, uploadedUrl, fileType, registrationTimeout.Token);
            return registration?.Url ?? uploadedUrl;
        }
    }
}
