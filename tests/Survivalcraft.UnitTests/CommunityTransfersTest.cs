using System.Net;
using System.Text.Json;
using Game;
using Game.Community.Application;
using Xunit;

namespace Survivalcraft.UnitTests;

public class CommunityTransfersTest {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RegistrationFollowsFileUploadAndHonorsCancellation(bool cancelAfterUpload) {
        using CancellationTokenSource cancellation = new();
        List<string> requests = [];
        using HttpClient httpClient = new(new TestHandler(async (request, token) => {
            string path = request.RequestUri.AbsolutePath;
            requests.Add(path);
            Assert.Equal(HttpMethod.Post, request.Method);
            switch (path) {
                case "/upyun/credentials":
                    Assert.Equal("Bearer test-token", request.Headers.Authorization?.ToString());
                    return Response("""
                        {"policy":"test-policy","authorization":"test-signature","uploadUrl":"https://upload.upyun.com/test-file"}
                        """);
                case "/test-file":
                    Assert.Null(request.Headers.Authorization);
                    await request.Content.CopyToAsync(Stream.Null, token);
                    if (cancelAfterUpload) {
                        cancellation.Cancel();
                    }
                    return Response("""{"code":200,"url":"/fixture.scmod"}""");
                default:
                    Assert.Equal("/upload", path);
                    Assert.Equal("Bearer test-token", request.Headers.Authorization?.ToString());
                    using (JsonDocument body = JsonDocument.Parse(await request.Content.ReadAsStringAsync(token))) {
                        Assert.Equal("https://file.suancaixianyu.cn/fixture.scmod", body.RootElement.GetProperty("path").GetString());
                        Assert.Equal((int)CommunityFileType.Mod, body.RootElement.GetProperty("type").GetInt32());
                    }
                    return Response("""{"code":200,"data":{"url":"https://cdn.example/fixture.scmod"}}""");
            }
        }));
        CommunityUploads uploads = new(new CommunityUploadClient(httpClient));
        List<float> progress = [];
        using MemoryStream file = new([1, 2, 3]);

        Task<string> upload = uploads.UploadAsync("https://api.example", "test-token", "fixture.scmod",
            file, progress.Add, cancellation.Token);
        if (cancelAfterUpload) {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => upload);
            Assert.Equal(["/upyun/credentials", "/test-file"], requests);
        }
        else {
            Assert.Equal("https://cdn.example/fixture.scmod", await upload);
            Assert.Equal(["/upyun/credentials", "/test-file", "/upload"], requests);
        }
        Assert.Contains(100f, progress);
    }

    [Fact]
    public async Task DownloadPausedBeforeImportLeavesItUnimported() {
        using CancellationTokenSource cancellation = new();
        using HttpClient httpClient = new(new TestHandler((request, _) => {
            Assert.Equal(HttpMethod.Get, request.Method);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new ByteArrayContent([1, 2, 3])
            });
        }));
        TestFeedback feedback = new();
        CommunityDownloads downloads = new(new CommunityHttpDownloader(httpClient), feedback);
        CommunityDownloadQueueItem item = new() { Url = "https://cdn.example/fixture.scmod", FileName = "fixture.scmod" };
        bool imported = false;

        CommunityFileDownloadResult result = await downloads.ExecuteAsync(item, cancellation.Token, null, () => {
            item.PauseRequested = true;
            cancellation.Cancel();
        }, () => imported = true);

        Assert.True(result.Paused);
        Assert.False(result.Canceled);
        Assert.False(imported);
        Assert.False(feedback.Reported);
    }

    static HttpResponseMessage Response(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json) };

    sealed class TestHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }

    sealed class TestFeedback : IDownloadFeedbackReporter {
        public bool Reported { get; private set; }

        public Task ReportAsync(CommunityDownloadFeedbackInfo feedbackInfo, CancellationToken cancellationToken = default) {
            Reported = true;
            return Task.CompletedTask;
        }
    }
}
