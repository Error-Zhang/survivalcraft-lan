using System.Net;
using Game;
using Game.Community.Application;
using Xunit;

namespace Survivalcraft.UnitTests;

public class CommunitySessionsTest {
    const string FirstServer = "https://one.example";
    const string SecondServer = "https://two.example";

    [Fact]
    public void EachServerRestoresItsOwnSessionOnce() {
        TestSessionStore store = new();
        store.TrySave(FirstServer, "first", new UserData());
        store.TrySave(SecondServer, "second", new UserData());
        using HttpClient httpClient = new(new LogoutHandler());
        CommunitySessions sessions = new(new CommunityAuthClient(httpClient), store);

        Assert.True(sessions.Restore(FirstServer));
        Assert.True(sessions.Restore(SecondServer));
        Assert.False(sessions.Restore(FirstServer));
        Assert.Equal([FirstServer, SecondServer], store.LoadedServers);
        Assert.Equal("first", sessions.Get(FirstServer).Token);
        Assert.Equal("second", sessions.Get(SecondServer).Token);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LogoutCompletionPreservesAReplacementSession(bool signInAgain) {
        LogoutHandler http = new();
        using HttpClient httpClient = new(http);
        TestSessionStore store = new();
        CommunitySessions sessions = new(new CommunityAuthClient(httpClient), store);
        sessions.RecordLogin(FirstServer, new LoginData { Token = "previous", User = new UserData() });
        sessions.Save(FirstServer);

        Task<bool> logout = sessions.LogoutAsync(FirstServer, sessions.Get(FirstServer));
        Assert.Null(sessions.Get(FirstServer));
        Assert.False(sessions.Restore(FirstServer));
        if (signInAgain) {
            sessions.RecordLogin(FirstServer, new LoginData { Token = "replacement", User = new UserData() });
            sessions.Save(FirstServer);
        }

        http.Response.SetResult(new HttpResponseMessage(HttpStatusCode.OK));
        Assert.True(await logout);
        sessions.CompleteLogout(FirstServer);

        Assert.Equal(signInAgain ? "replacement" : null, store.Load(FirstServer)?.Token);
    }

    sealed class TestSessionStore : ICommunitySessionStore {
        readonly Dictionary<string, LoginData> m_entries = [];
        public List<string> LoadedServers { get; } = [];

        public LoginData Load(string apiBaseUrl) {
            LoadedServers.Add(apiBaseUrl);
            return m_entries.GetValueOrDefault(apiBaseUrl);
        }

        public Exception TrySave(string apiBaseUrl, string token, UserData user) {
            m_entries[apiBaseUrl] = new LoginData { Token = token, User = user };
            return null;
        }

        public Exception TryDelete(string apiBaseUrl) {
            m_entries.Remove(apiBaseUrl);
            return null;
        }
    }

    sealed class LogoutHandler : HttpMessageHandler {
        public TaskCompletionSource<HttpResponseMessage> Response { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
            Assert.Equal("/user/logout", request.RequestUri.AbsolutePath);
            return Response.Task.WaitAsync(cancellationToken);
        }
    }
}
