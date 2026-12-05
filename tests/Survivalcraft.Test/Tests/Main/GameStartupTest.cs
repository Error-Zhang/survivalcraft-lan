using System;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Silk.NET.OpenAL;
using Xunit;
#pragma warning disable CS8618

namespace Survivalcraft.Test;

[TestCaseOrderer("Survivalcraft.Test.PriorityOrderer", "Survivalcraft.Test")]
public sealed class GameStartupTest : IClassFixture<GameFixture> {
    private readonly GameFixture fixture;
    private GameContext server => fixture.Server;
    private GameContext client => fixture.Client;

    public GameStartupTest(GameFixture fixture) {
        this.fixture = fixture;
    }

    // 串行按顺序执行以下所有测试方法，测试间互相依赖
    // 运行测试时请先编译测试模组
    // 右键测试项目->运行测试
    // 比较考验性能，测试环境r7 1700 + 16G内存
    [Fact, TestOrder(Priority = 1)]
    public async Task TestWorldCreation() {
        await GameTools.DisablePlayWithFriendsPrompt(server);
        await server.PushCommandAsync("CLICK_WIDGET Play");
        bool playScreenEntered = await server.WaitLogAsync("Entered screen \"Play\"");
        Assert.True(playScreenEntered, "Failed to enter the Play screen");

        await server.PushCommandAsync("CLICK_WIDGET NewWorld");
        bool newWorldScreenEntered = await server.WaitLogAsync("Entered screen \"NewWorld\"");
        Assert.True(newWorldScreenEntered, "Failed to enter the New World screen");

        await server.PushCommandAsync("CLICK_WIDGET OpenToLan");
        await server.PushCommandAsync("CLICK_WIDGET Play");
        bool gameEntered = await server.WaitLogAsync("Entered screen \"Game\"");
        Assert.True(gameEntered, $"Failed to enter the Game screen\nServer log:\n{server.GetRecentLogText(160)}");

        bool playerScreen = await server.WaitLogAsync("Entered screen \"Player\"");
        Assert.True(playerScreen, "Failed to load the Player screen");

        await server.PushCommandAsync("CLICK_WIDGET PlayButton");
        bool serverIntoPlaying = await server.WaitLogAsync("Player into playing.");
        Assert.True(serverIntoPlaying, $"Failed to put server player into playing state\nServer log:\n{server.GetRecentLogText(160)}");

        object? playerComponents = await server.PushCommandAsync("FUNC " + """
            var player = GameManager.Project.FindSubsystem<SubsystemPlayers>().ComponentPlayers.First();
            var eating = player.Entity.FindComponent<ComponentPlayerEating>();
            var hammer = player.Entity.FindComponent<ComponentPlayerHammerAttack>();
            float charge = 0f;
            return eating != null && hammer != null
                && !player.TryEatNetworkFood(-1, BuiltInBlocks.Air, Engine.Vector3.Zero)
                && player.ApplyNetworkHammerCharge(HammerChargeAction.Cancel, Engine.Vector3.Zero, ref charge, false);
            """);
        Assert.True(Assert.IsType<bool>(playerComponents));

        object? configuredBehavior = await server.PushCommandAsync("FUNC " + """
            var miner = GameManager.Project.FindSubsystem<SubsystemPlayers>().ComponentPlayers.First().ComponentMiner;
            var behaviors = GameManager.Project.FindSubsystem<SubsystemBlockBehaviors>();
            var ids = new[] { "empty_bucket", "water_bucket", "magma_bucket", "sand", "match" };
            var priorities = ids.Select(id => BlocksManager.GetBlockIndexById(id, true))
                .Select(index => behaviors.GetUsePriority(Terrain.MakeBlockValue(index), miner));
            var worldSettings = GameManager.Project.FindSubsystem<SubsystemGameInfo>().WorldSettings;
            var gameMode = worldSettings.GameMode;
            int hammerValue = Terrain.MakeBlockValue(BlocksManager.GetBlockIndexById("iron_hammer", true));
            worldSettings.GameMode = GameMode.Survival;
            int survivalHammerPriority = behaviors.GetUsePriority(hammerValue, miner);
            worldSettings.GameMode = GameMode.Creative;
            int creativeHammerPriority = behaviors.GetUsePriority(hammerValue, miner);
            worldSettings.GameMode = gameMode;
            bool sandCollapses = BlocksManager.Blocks[BuiltInBlocks.Sand].GetIsCollapsable(BuiltInBlocks.Sand);
            bool kelpCanBeUsedInFurniture = BlocksManager.Blocks[BuiltInBlocks.Kelp].CanBlockBeBuiltIntoFurniture(BuiltInBlocks.Kelp);
            var buckets = Enumerable.Range(0, BlocksManager.Blocks.Length)
                .Where(index => behaviors.GetBlockBehaviors(index).Any(behavior => behavior is SubsystemBucketBlockBehavior))
                .Select(index => BlocksManager.GetBlockId(index))
                .OrderBy(id => id, StringComparer.Ordinal);
            var milkBucketBehaviors = behaviors.GetBlockBehaviors(BuiltInBlocks.MilkBucket).Select(behavior => behavior.GetType().Name);
            var ironDoorBehaviors = behaviors.GetBlockBehaviors(BuiltInBlocks.IronDoor).Select(behavior => behavior.ValuesDictionary.DatabaseObject.Name);
            var pistonBehaviors = behaviors.GetBlockBehaviors(BuiltInBlocks.Piston).Select(behavior => behavior.ValuesDictionary.DatabaseObject.Name);
            return string.Join("|", string.Join(",", priorities), survivalHammerPriority, creativeHammerPriority, sandCollapses, kelpCanBeUsedInFurniture,
                string.Join(",", buckets), string.Join(",", milkBucketBehaviors), string.Join(",", ironDoorBehaviors), string.Join(",", pistonBehaviors));
            """);
        Assert.Equal("1500,1500,1500,0,1|0|3000|True|True|empty_bucket,magma_bucket,milk_bucket,paint_bucket,paint_stripper_bucket,"
            + "pumpkin_soup_bucket,rotten_milk_bucket,rotten_pumpkin_soup_bucket,water_bucket|SubsystemRotBlockBehavior,SubsystemBucketBlockBehavior"
            + "|DoorBehavior,ElectricBlockBehavior|PistonBlockBehavior,ElectricBlockBehavior",
            Assert.IsType<string>(configuredBehavior));

        object? recipeBehavior = await server.PushCommandAsync("FUNC " + """
            var terrain = GameManager.Project.FindSubsystem<SubsystemTerrain>();
            string carpet = BlocksManager.Blocks[BuiltInBlocks.Carpet].GetCraftingId(BuiltInBlocks.Carpet);
            string stripper = BlocksManager.Blocks[BuiltInBlocks.PaintStripperBucket].GetCraftingId(BuiltInBlocks.PaintStripperBucket);
            string paintBucket = BlocksManager.Blocks[BuiltInBlocks.PaintBucket].GetCraftingId(BuiltInBlocks.PaintBucket);
            var ingredients = new string[9];
            ingredients[0] = carpet + ":1";
            ingredients[1] = stripper + ":0";
            var recipe = CraftingRecipesManager.FindMatchingRecipe(terrain, ingredients, 1f, 10f);
            return recipe != null && recipe.ResultValue == Terrain.MakeBlockValue(BuiltInBlocks.Carpet)
                && Terrain.ExtractContents(recipe.RemainsValue) == BuiltInBlocks.PaintStripperBucket
                && CraftingRecipesManager.Recipes.Any(candidate => Terrain.ExtractContents(candidate.ResultValue) == BuiltInBlocks.PaintBucket
                    && candidate.Ingredients.Any(ingredient => ingredient != null && ingredient.StartsWith(paintBucket + ":", StringComparison.Ordinal)));
            """);
        Assert.True(Assert.IsType<bool>(recipeBehavior));
    }

    [Fact, TestOrder(Priority = 2)]
    public async Task TestServerConnection() {
        await client.PushCommandAsync("EXEC " +
            GameTools.ReadScript("GameStartup/SwitchToGameLoadingCode.cs")
            .Replace("{0}", server.GamePort.ToString()));

        bool connected = await client.WaitLogAsync($"Connected: 127.0.0.1:{server.GamePort}");
        Assert.True(connected, "Client failed to connect to the server.");

        bool playerScreen = await client.WaitLogAsync("Entered screen \"Player\"");
        Assert.True(playerScreen, "Failed to load the Player screen");

        await client.PushCommandAsync("CLICK_WIDGET PlayButton");
        bool intoPlaying = await client.WaitLogAsync("Player into playing.");
        Assert.True(intoPlaying,
            $"Client did not enter the playing state.\nClient log:\n{client.GetRecentLogText(140)}\nServer log:\n{server.GetRecentLogText(140)}");
    }

    //[Fact, TestOrder(Priority = 3)]
    public async Task TestServerReconnection() {
        await client.PushCommandAsync("EXEC " +
            GameTools.ReadScript("GameStartup/DisconnectCode.cs"));

        bool mainMenuEntered = await client.WaitLogAsync("Entered screen \"MainMenu\"");
        Assert.True(mainMenuEntered, "Client failed to enter the MainMenu screen after quitting.");

        await client.PushCommandAsync("EXEC " + GameTools.ReadScript("GameStartup/SwitchToGameLoadingCode.cs").Replace("{0}", server.GamePort.ToString()));

        bool gameLoadingEntered = await client.WaitLogAsync("Entered screen \"GameLoading\"");
        Assert.True(gameLoadingEntered, "Client failed to enter the GameLoading screen during reconnection.");

        bool connected = await client.WaitLogAsync($"Connected: 127.0.0.1:{server.GamePort}");
        Assert.True(connected, "Client failed to reconnect to the server.");

        bool gameEntered = await client.WaitLogAsync("Entered screen \"Game\"");
        Assert.True(gameEntered, "Failed to enter the Game screen");

        bool intoPlaying = await client.WaitLogAsync("Player into playing.");
        Assert.True(intoPlaying, "Failed into playing state");
    }

    //[Fact, TestOrder(Priority = 4)]
    public async Task TestServerReconnectionWithServerExitFirst() {
        // 关闭服务器
        await server.PushCommandAsync("EXEC " +
            GameTools.ReadScript("GameStartup/DisconnectCode.cs"));

        // 等待客户端日志以确认对话框已显示
        bool disconnectDialogShown = await client.WaitLogAsync("Dialog shown: Disconnected");
        Assert.True(disconnectDialogShown, "Client did not show the Disconnected dialog.");

        await server.PushCommandAsync("EXEC " +
            GameTools.ReadScript("GameStartup/ServerRestartCode.cs"));
        await client.PushCommandAsync("EXEC " +
            GameTools.ReadScript("GameStartup/HideAllDialogsCode.cs"));
        await client.PushCommandAsync("EXEC " +
            GameTools.ReadScript("GameStartup/SwitchToGameLoadingCode.cs")
            .Replace("{0}", server.GamePort.ToString()));

        bool clientGameEntered = await client.WaitLogAsync("Entered screen \"Game\"");
        Assert.True(clientGameEntered, "Client failed to enter the Game screen");

        bool clientIntoPlaying = await client.WaitLogAsync("Player into playing.");
        Assert.True(clientIntoPlaying, "Client failed into playing state");
    }

    [Fact]
    public void Dispose() {
        fixture.ThrowIfAnyContextHasError();
    }
}
