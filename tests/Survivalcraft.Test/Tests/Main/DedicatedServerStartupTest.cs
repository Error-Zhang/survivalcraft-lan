using System.Globalization;
using System.Xml.Linq;
using Xunit;

namespace Survivalcraft.Test;

public sealed class DedicatedServerGameFixture : GameFixture {
    protected override bool StartMainPair => false;
}

public sealed class DedicatedServerStartupTest(DedicatedServerGameFixture fixture) : IClassFixture<DedicatedServerGameFixture> {
    private const string WorldName = "Dedicated Test World";
    private const string EnteredMainMenu = "Entered screen \"MainMenu\"";
    private static readonly TimeSpan JoinTimeout = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan JoinPollInterval = TimeSpan.FromMilliseconds(350);

    [Fact]
    public async Task ClientJoinsAndReconnectsAfterGracefulServerRestart() {
        string dataDirectory = Directory.CreateTempSubdirectory("sc-dedicated-test-").FullName;
        try {
            GameContext client = fixture.CreateContext("DedicatedClient");
            client.Start();
            Assert.True(await client.WaitLogAsync(EnteredMainMenu, GameFixture.StartupTimeoutSeconds), client.GetRecentLogText());
            object? sampleCount = await client.PushCommandAsync("FUNC "
                + "var input = Game.ContentManager.GetStream(\"Music/AloneForever.ogg\"); "
                + "var source = Engine.Media.SoundData.Stream(input); "
                + "var buffer = new byte[4096]; "
                + "return source.Read(buffer, 0, buffer.Length);");
            Assert.True(Assert.IsType<int>(sampleCount) > 0);

            using (DedicatedServerProcess server = await DedicatedServerProcess.StartAsync(dataDirectory, WorldName)) {
                await ConnectAsync(client, server);
                await AssertWorldAsync(client);
                await client.PushCommandAsync("EXEC " + GameTools.ReadScript("GameStartup/DisconnectCode.cs"));
                Assert.True(await client.WaitLogAsync(EnteredMainMenu), client.GetRecentLogText());
                await server.StopAsync();
            }

            string projectPath = Assert.Single(Directory.EnumerateFiles(dataDirectory, "Project.xml", SearchOption.AllDirectories));
            Assert.Equal("Project", XDocument.Load(projectPath).Root?.Name.LocalName);

            using (DedicatedServerProcess server = await DedicatedServerProcess.StartAsync(dataDirectory, WorldName)) {
                await ConnectAsync(client, server);
                await AssertWorldAsync(client);
                await server.StopAsync();
            }
            fixture.ThrowIfAnyContextHasError();
        }
        finally {
            Directory.Delete(dataDirectory, recursive: true);
        }
    }

    private static async Task ConnectAsync(GameContext client, DedicatedServerProcess server) {
        int port = server.Port;
        try {
            await ConnectClientAsync(client, port);
        }
        catch (Exception error) {
            throw new InvalidOperationException(
                $"Client failed to join the dedicated world.{Environment.NewLine}{error.Message}"
                + $"{Environment.NewLine}Server output{Environment.NewLine}{server.ReadLog()}"
                + $"{Environment.NewLine}Client output{Environment.NewLine}{client.GetRecentLogText(180)}", error);
        }
    }

    private static async Task ConnectClientAsync(GameContext client, int port) {
        await client.PushCommandAsync("EXEC " + GameTools.ReadScript("GameStartup/SwitchToGameLoadingCode.cs")
            .Replace("{0}", port.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
        Assert.True(await client.WaitLogAsync($"Connected: 127.0.0.1:{port}", 45), client.GetRecentLogText());

        async Task<object?> ReadJoinState() {
            object? result = await client.PushCommandAsync("""
                FUNC var screen = Game.ScreensManager.CurrentScreen?.GetType().Name;
                return $"{screen}/{Game.NetworkManager.MyState}/{Game.NetworkManager.PlayerIndex}";
                """);
            if (result is "MainMenuScreen/NotConnected/-1") {
                throw new InvalidOperationException("Client disconnected during world entry.");
            }
            return result;
        }
        static bool Playing(object? value) => value is string state && state.StartsWith("GameScreen/Playing/", StringComparison.Ordinal);
        static bool CreatingPlayer(object? value) => value is string state && state.StartsWith("PlayerScreen/", StringComparison.Ordinal);
        // 首次连接也会短暂进入 GameScreen，等选人页面或准入完成后才能继续。
        object? joinState = await TestWaiter.UntilAsync(
            ReadJoinState,
            value => CreatingPlayer(value) || Playing(value),
            JoinTimeout,
            "Client did not load the dedicated world.",
            JoinPollInterval);
        if (CreatingPlayer(joinState)) {
            await client.PushCommandAsync("CLICK_WIDGET PlayButton");
            await TestWaiter.UntilAsync(ReadJoinState, Playing, JoinTimeout, "Client did not enter the playing state.", JoinPollInterval);
        }
    }

    private static async Task AssertWorldAsync(GameContext client) {
        object? worldName = await client.PushCommandAsync("FUNC " + """
            var project = Game.GameManager.Project;
            if (project.FindSubsystem<Game.Network.SubsystemNetwork>() == null) return null;
            return project.FindSubsystem<Game.SubsystemGameInfo>().WorldSettings.Identity.Name;
            """);
        Assert.Equal(WorldName, Assert.IsType<string>(worldName));
    }
}
