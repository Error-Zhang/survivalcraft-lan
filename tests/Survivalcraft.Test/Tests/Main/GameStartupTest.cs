using System;
using System.Threading;
using System.Threading.Tasks;
using Game;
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
        await AssertBuiltInMultiplayerAsync(server);

        object? playerComponents = await server.PushCommandAsync("FUNC " + """
            var player = GameManager.Project.FindSubsystem<SubsystemPlayers>().ComponentPlayers.First();
            var eating = player.Entity.FindComponent<ComponentPlayerEating>();
            var hammer = player.Entity.FindComponent<ComponentPlayerHammerAttack>();
            return eating != null && hammer != null;
            """);
        Assert.True(Assert.IsType<bool>(playerComponents));

        const string doorInteractionScript = "FUNC " + """
            var player = GameManager.Project.FindSubsystem<SubsystemPlayers>().ComponentPlayers.First();
            var terrain = GameManager.Project.FindSubsystem<SubsystemTerrain>();
            Engine.Vector3 position = player.ComponentBody.Position;
            var section = new Engine.Point3(
                Terrain.ToCell(position.X) >> TerrainColumn.SizeBits,
                Terrain.ToCell(position.Y) >> TerrainColumn.SizeBits,
                Terrain.ToCell(position.Z) >> TerrainColumn.SizeBits);
            if (!terrain.TerrainUpdater.IsLocalSectionLoaded(section)) {
                return "Waiting for terrain";
            }

            // 门、支撑块和射线路径都在玩家所在分段的内部。
            int x = (section.X << TerrainColumn.SizeBits) + 6;
            int y = (section.Y << TerrainColumn.SizeBits) + 6;
            int z = (section.Z << TerrainColumn.SizeBits) + 6;
            terrain.ChangeCell(x, y, z, BuiltInBlocks.Air);
            terrain.ChangeCell(x, y + 1, z, BuiltInBlocks.Air);
            terrain.ChangeCell(x, y, z + 1, BuiltInBlocks.Air);
            terrain.ChangeCell(x, y, z + 2, BuiltInBlocks.Air);
            terrain.ChangeCell(x, y - 1, z, Terrain.MakeBlockValue(BuiltInBlocks.Granite));
            long door = Terrain.MakeBlockValue(BuiltInBlocks.WoodenDoor);
            terrain.ChangeCell(x, y, z, door);
            int lower = terrain.Terrain.GetCellContents(x, y, z);
            int upper = terrain.Terrain.GetCellContents(x, y + 1, z);
            if (lower != BuiltInBlocks.WoodenDoor || upper != BuiltInBlocks.WoodenDoor) {
                return $"Door fixture at ({x}, {y}, {z}) has lower={lower}, upper={upper}.";
            }
            try {
                player.ComponentBody.Position = new Engine.Vector3(x + 0.5f, y, z + 2.5f);
                var ray = new Engine.Ray3(new Engine.Vector3(x + 0.5f, y + 0.5f, z + 2.5f), -Engine.Vector3.UnitZ);
                var hit = player.ComponentMiner.Raycast<TerrainRaycastResult>(ray, RaycastMode.Interaction, raycastBodies: false, raycastMovingBlocks: false);
                if (!hit.HasValue || hit.Value.CellFace.X != x || hit.Value.CellFace.Y != y || hit.Value.CellFace.Z != z) {
                    return $"Door ray at {ray.Position} missed ({x}, {y}, {z}); hit={hit?.CellFace}, eye={player.ComponentCreatureModel.EyePosition}.";
                }
                player.DealWithPlayerInteract(0, 0, 1, new PlayerInput { Interact = ray }, hit, null, out bool handled, out var action);
                bool open = DoorBlock.GetOpen(Terrain.ExtractData(terrain.Terrain.GetCellValue(x, y, z)));
                return handled && action == ComponentPlayer.InteractAction.Interact && open
                    ? "Opened"
                    : $"Door interaction handled={handled}, action={action}, open={open}.";
            }
            finally {
                player.ComponentBody.Position = position;
            }
            """;
        string doorInteraction = await TestWaiter.UntilAsync(
            async () => Assert.IsType<string>(await server.PushCommandAsync(doorInteractionScript)),
            result => result != "Waiting for terrain",
            TestTimeouts.LongEventually,
            "The player's terrain section was not ready for the door fixture.");
        Assert.True(doorInteraction == "Opened", doorInteraction);

        object? configuredBehavior = await server.PushCommandAsync("FUNC " + """
            var miner = GameManager.Project.FindSubsystem<SubsystemPlayers>().ComponentPlayers.First().ComponentMiner;
            var behaviors = GameManager.Project.FindSubsystem<SubsystemBlockBehaviors>();
            var ids = new[] { "empty_bucket", "water_bucket", "magma_bucket", "sand", "match" };
            var priorities = ids.Select(id => BlockRegistry.Current.GetBlockIndexById(id, true))
                .Select(index => behaviors.GetUsePriority(Terrain.MakeBlockValue(index), miner));
            var worldSettings = GameManager.Project.FindSubsystem<SubsystemGameInfo>().WorldSettings;
            var gameMode = worldSettings.Rules.GameMode;
            long hammerValue = Terrain.MakeBlockValue(BlockRegistry.Current.GetBlockIndexById("iron_hammer", true));
            worldSettings.Rules.GameMode = GameMode.Survival;
            int survivalHammerPriority = behaviors.GetUsePriority(hammerValue, miner);
            worldSettings.Rules.GameMode = GameMode.Creative;
            int creativeHammerPriority = behaviors.GetUsePriority(hammerValue, miner);
            worldSettings.Rules.GameMode = gameMode;
            bool sandCollapses = BlockRegistry.Current.Blocks[BuiltInBlocks.Sand].GetIsCollapsable(BuiltInBlocks.Sand);
            bool kelpCanBeUsedInFurniture = BlockRegistry.Current.Blocks[BuiltInBlocks.Kelp].CanBlockBeBuiltIntoFurniture(BuiltInBlocks.Kelp);
            var buckets = Enumerable.Range(0, BlockRegistry.Current.Blocks.Length)
                .Where(index => behaviors.GetBlockBehaviors(index).Any(behavior => behavior is SubsystemBucketBlockBehavior))
                .Select(index => BlockRegistry.Current.GetBlockId(index))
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
            string carpet = BlockRegistry.Current.Blocks[BuiltInBlocks.Carpet].GetCraftingId(BuiltInBlocks.Carpet);
            string stripper = BlockRegistry.Current.Blocks[BuiltInBlocks.PaintStripperBucket].GetCraftingId(BuiltInBlocks.PaintStripperBucket);
            string paintBucket = BlockRegistry.Current.Blocks[BuiltInBlocks.PaintBucket].GetCraftingId(BuiltInBlocks.PaintBucket);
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

    [Fact, TestOrder(Priority = 3)]
    public async Task TestAutoJumpHonorsTheObstacleInEachColumn() {
        object? result = await server.PushCommandAsync("FUNC " + """
            var player = GameManager.Project.FindSubsystem<SubsystemPlayers>().ComponentPlayers.First();
            var autoJump = player.Entity.FindComponent<ComponentAutoJump>();
            var body = player.ComponentBody;
            var locomotion = player.ComponentLocomotion;
            var terrain = GameManager.Project.FindSubsystem<SubsystemTerrain>();
            int x = Terrain.ToCell(body.Position.X);
            int z = Terrain.ToCell(body.Position.Z);
            // 在玩家当前加载范围内布置障碍。
            int y = Terrain.ToCell(body.Position.Y) + 8;

            Vector3 oldPosition = body.Position;
            Quaternion oldRotation = body.Rotation;
            Vector3 oldCollision = body.CollisionVelocityChange;
            Vector2? oldWalk = locomotion.LastWalkOrder;
            float oldJump = locomotion.JumpOrder;
            float oldCrouch = body.CrouchFactor;
            bool oldAlwaysEnabled = autoJump.m_alwaysEnabled;
            bool oldCollided = autoJump.m_collidedWithBody;
            double oldJumpTime = autoJump.m_lastAutoJumpTime;
            var oldCells = new long[3, 2];
            for (int side = 0; side < 3; side++) {
                for (int height = 0; height < 2; height++) {
                    oldCells[side, height] = terrain.Terrain.GetCellValue(x + 1, y + height, z + side - 1);
                    terrain.ChangeCell(x + 1, y + height, z + side - 1, BuiltInBlocks.Air);
                }
            }
            try {
                body.Position = new Vector3(x + 0.5f, y, z + 0.5f);
                body.Rotation = Quaternion.Identity;
                body.CollisionVelocityChange = -Vector3.UnitX;
                body.CrouchFactor = 0f;
                locomotion.LastWalkOrder = Vector2.UnitX;
                locomotion.JumpOrder = 0f;
                autoJump.m_alwaysEnabled = true;
                autoJump.m_collidedWithBody = false;
                autoJump.m_lastAutoJumpTime = double.NegativeInfinity;

                terrain.ChangeCell(x + 1, y, z + 1, Terrain.MakeBlockValue(BuiltInBlocks.Cactus));
                autoJump.Update(0f);
                if (locomotion.JumpOrder != 0f) {
                    return false;
                }
                terrain.ChangeCell(x + 1, y, z + 1, Terrain.MakeBlockValue(BuiltInBlocks.Granite));
                autoJump.Update(0f);
                return locomotion.JumpOrder > 0f;
            }
            finally {
                for (int side = 0; side < 3; side++) {
                    for (int height = 0; height < 2; height++) {
                        terrain.ChangeCell(x + 1, y + height, z + side - 1, oldCells[side, height]);
                    }
                }
                body.Position = oldPosition;
                body.Rotation = oldRotation;
                body.CollisionVelocityChange = oldCollision;
                body.CrouchFactor = oldCrouch;
                locomotion.LastWalkOrder = oldWalk;
                locomotion.JumpOrder = oldJump;
                autoJump.m_alwaysEnabled = oldAlwaysEnabled;
                autoJump.m_collidedWithBody = oldCollided;
                autoJump.m_lastAutoJumpTime = oldJumpTime;
            }
            """);
        Assert.True(Assert.IsType<bool>(result));
    }

    [Fact, TestOrder(Priority = 4)]
    public async Task TestFertilizerIsConsumedOnlyWhenSoilChanges() {
        object? result = await server.PushCommandAsync("FUNC " + """
            var player = GameManager.Project.FindSubsystem<SubsystemPlayers>().ComponentPlayers.First();
            var terrain = GameManager.Project.FindSubsystem<SubsystemTerrain>();
            var fertilizer = GameManager.Project.FindSubsystem<SubsystemFertilizerBlockBehavior>();
            var body = player.ComponentBody;
            var inventory = player.ComponentMiner.Inventory;
            int slot = inventory.ActiveSlotIndex;
            int oldCount = inventory.GetSlotCount(slot);
            long oldItem = inventory.GetSlotValue(slot);
            int saltpeter = BlockRegistry.Current.GetBlockIndexById("saltpeter_chunk", true);
            var oldPosition = body.Position;
            int x = Terrain.ToCell(oldPosition.X), z = Terrain.ToCell(oldPosition.Z);
            // 在玩家当前加载范围内布置耕地。
            int y = Terrain.ToCell(oldPosition.Y) + 8;
            long oldCell = terrain.Terrain.GetCellValue(x, y, z);
            try {
                inventory.RemoveSlotItems(slot, oldCount);
                inventory.AddSlotItems(slot, saltpeter, 2);
                body.Position = new Vector3(x + 0.5f, y + 1f, z + 0.5f);
                player.ComponentCreatureModel.Update(0f);
                Ray3 ray = new(player.ComponentCreatureModel.EyePosition, -Vector3.UnitY);
                terrain.ChangeCell(x, y, z, Terrain.MakeBlockValue(BuiltInBlocks.Granite));
                if (fertilizer.OnUse(ray, player.ComponentMiner) || inventory.GetSlotCount(slot) != 2) {
                    return false;
                }
                terrain.ChangeCell(x, y, z, Terrain.MakeBlockValue(BuiltInBlocks.Soil));
                if (!fertilizer.OnUse(ray, player.ComponentMiner) || inventory.GetSlotCount(slot) != 1) {
                    return false;
                }
                return SoilBlock.GetNitrogen(Terrain.ExtractData(terrain.Terrain.GetCellValue(x, y, z))) == 3
                    && !fertilizer.OnUse(ray, player.ComponentMiner)
                    && inventory.GetSlotCount(slot) == 1;
            }
            finally {
                terrain.ChangeCell(x, y, z, oldCell);
                inventory.RemoveSlotItems(slot, inventory.GetSlotCount(slot));
                if (oldCount > 0) {
                    inventory.AddSlotItems(slot, oldItem, oldCount);
                }
                body.Position = oldPosition;
            }
            """);
        Assert.True(Assert.IsType<bool>(result));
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
        await AssertBuiltInMultiplayerAsync(client);
    }

    private static async Task AssertBuiltInMultiplayerAsync(GameContext context) {
        string modsDirectory = Path.Combine(context.RunDirectory, "Mods");
        Assert.False(File.Exists(Path.Combine(modsDirectory, "Survivalcraft.Multiplayer.scmod")));
        Assert.False(File.Exists(Path.Combine(modsDirectory, "Survivalcraft.CompatNet.scmod")));

        object? builtInMultiplayer = await context.PushCommandAsync("FUNC " + """
            return Game.NetworkManager.CanHostLan
                && Game.CompatNetCore.NetworkBridgeReady
                && typeof(Game.Network.PacketManager).Assembly == typeof(Game.NetworkManager).Assembly
                && Game.GameManager.Project.FindSubsystem<Game.Network.SubsystemNetwork>() != null;
            """);
        Assert.True(Assert.IsType<bool>(builtInMultiplayer));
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
