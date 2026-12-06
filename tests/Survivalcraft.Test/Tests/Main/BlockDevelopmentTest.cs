using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Xunit;

namespace Survivalcraft.Test;

public sealed class BlockDevelopmentFixture : GameFixture {
    protected override void ConfigureContext(GameContext context) {
        int version = context.RoleName == "Server" ? 1 : 2;
        Directory.CreateDirectory(context.RunDirectory);
        string pack = Path.Combine(context.RunDirectory, "BlockDevelopment.scmod");
        using (ZipArchive archive = ZipFile.Open(pack, ZipArchiveMode.Create)) {
            using (StreamWriter metadata = new(archive.CreateEntry("modinfo.json").Open())) {
                metadata.Write($$"""
                    { "PackageName": "example.blocks", "Name": "Block Development Example", "Version": "{{version}}.0",
                      "Author": "Test", "ApiVersion": "1.9.0.2", "ScVersion": "2.4.0.0" }
                    """);
            }
            string fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "BlockDevelopment", $"010-Construction-v{version}.yml");
            archive.CreateEntryFromFile(fixture, "Assets/Blocks/example.blocks/010-Construction.yml");
        }
        context.InstallMod(pack);
    }
}

public sealed class BlockDevelopmentTest(BlockDevelopmentFixture fixture) : IClassFixture<BlockDevelopmentFixture> {
    [Fact]
    public async Task YamlBlockKeepsItsStateAcrossRegistryReordering() {
        GameContext original = fixture.Server;
        await GameTools.DisablePlayWithFriendsPrompt(original);
        string projectFile = Assert.IsType<string>(await original.PushCommandAsync("FUNC " + """
            var world = WorldsManager.CreateWorld(new WorldSettings {
                Name = "Block upgrade", Seed = "block-definition-upgrade", OpenToLan = true
            });
            return Storage.GetSystemPath(Storage.CombinePaths(world.DirectoryName, "Project.xml"));
            """));
        XElement projectXml = XElement.Load(projectFile);
        XElement tileMapping = projectXml.Descendants("Value")
            .Single(value => (string?)value.Attribute("Value") == "example.blocks:painted_tile");
        tileMapping.SetAttributeValue("Name", "4095");
        projectXml.Save(projectFile);
        await original.PushCommandAsync("EXEC WorldsManager.UpdateWorldsList(); ScreensManager.SwitchScreen(\"GameLoading\", WorldsManager.WorldInfos.Single(), null);");
        Assert.True(await original.WaitLogAsync("Entered screen \"Player\""), original.GetRecentLogText());
        await original.PushCommandAsync("CLICK_WIDGET PlayButton");
        Assert.True(await original.WaitLogAsync("Player into playing."), original.GetRecentLogText());
        string saved = Assert.IsType<string>(await original.PushCommandAsync("FUNC " + """
            int index = BlockRegistry.Current.GetBlockIndexById("example.blocks:painted_tile", true);
            var player = GameManager.Project.FindSubsystem<SubsystemPlayers>().ComponentPlayers.First();
            var terrain = GameManager.Project.FindSubsystem<SubsystemTerrain>();
            var position = player.ComponentBody.Position;
            var point = new Point3(Terrain.ToCell(position.X) + 2, Terrain.ToCell(position.Y), Terrain.ToCell(position.Z));
            var block = BlockRegistry.Current.Blocks[index];
            var paintable = IPaintableBlock.Find(block) ?? throw new InvalidOperationException("Missing paint capability.");
            long value = paintable.Paint(terrain, Terrain.MakeBlockValue(index), 6);
            terrain.ChangeCell(point.X, point.Y, point.Z, value);
            var inventory = player.Entity.FindComponent<ComponentInventory>(true);
            int slot = Enumerable.Range(0, inventory.SlotsCount).First(i => inventory.GetSlotCount(i) == 0);
            inventory.AddSlotItems(slot, value, 1);
            if (inventory.GetSlotValue(slot) != value || paintable.GetPaintColor(value) != 6) {
                throw new InvalidOperationException("Could not equip or paint the example block.");
            }
            var design = new FurnitureDesign(terrain) { Index = 0, Name = "Painted Tile" };
            design.SetValues(2, new[] { value, 0, 0, 0, 0, 0, 0, 0 });
            string pack = FurniturePacksManager.CreateFurniturePack("Block Upgrade", new[] { design });
            return string.Join(",", point.X, point.Y, point.Z, slot, index, value, pack);
            """));
        string[] state = saved.Split(',');
        Assert.Equal("4095", state[4]);
        await original.PushCommandAsync("EXEC " + GameTools.ReadScript("GameStartup/DisconnectCode.cs"));
        Assert.True(await original.WaitLogAsync("Entered screen \"MainMenu\""), original.GetRecentLogText());

        GameContext upgraded = fixture.CreateContext("UpgradedServer");
        CopyDirectory(Path.Combine(original.RunDirectory, "doc", "Worlds"), Path.Combine(upgraded.RunDirectory, "doc", "Worlds"));
        CopyDirectory(Path.Combine(original.RunDirectory, "doc", "FurniturePacks"), Path.Combine(upgraded.RunDirectory, "doc", "FurniturePacks"));
        original.Dispose();
        upgraded.Start();
        Assert.True(await upgraded.WaitLogAsync("Entered screen \"MainMenu\""), upgraded.GetRecentLogText());
        int newWorldIndex = Assert.IsType<int>(await upgraded.PushCommandAsync("FUNC return BlockRegistry.Current.GetBlockIndexById(\"example.blocks:painted_tile\", true);"));
        Assert.NotEqual(int.Parse(state[4], System.Globalization.CultureInfo.InvariantCulture), newWorldIndex);
        await upgraded.PushCommandAsync("EXEC WorldsManager.UpdateWorldsList(); ScreensManager.SwitchScreen(\"GameLoading\", WorldsManager.WorldInfos[0], null);");
        Assert.True(await upgraded.WaitLogAsync("Player into playing."), upgraded.GetRecentLogText());

        string inspect = $$"""
            var project = GameManager.Project;
            var terrain = project.FindSubsystem<SubsystemTerrain>();
            int index = BlockRegistry.Current.GetBlockIndexById("example.blocks:painted_tile", true);
            var block = BlockRegistry.Current.Blocks[index];
            var paintable = IPaintableBlock.Find(block) ?? throw new InvalidOperationException("Missing paint capability.");
            long value = terrain.Terrain.GetCellValue({{state[0]}}, {{state[1]}}, {{state[2]}});
            bool identityMatches = index == {{state[4]}} && BlockRegistry.Current.GetBlockId(index) == "example.blocks:painted_tile";
            bool cellMatches = Terrain.ExtractContents(value) == index && paintable.GetPaintColor(value) == 6;
            """;
        object? result = await upgraded.PushCommandAsync("FUNC " + inspect + $$"""
            var player = project.FindSubsystem<SubsystemPlayers>().ComponentPlayers.First();
            var inventory = player.Entity.FindComponent<ComponentInventory>(true);
            long stored = inventory.GetSlotValue({{state[3]}});
            long furniture = FurniturePacksManager.LoadFurniturePack(terrain, "{{state[6]}}").Single().GetValue(0);
            var drops = new List<BlockDropValue>();
            block.GetDropValues(terrain, value, BuiltInBlocks.Air, 0, drops, out _);
            var ingredients = new string[9];
            ingredients[0] = "planks:0";
            long crafted = CraftingRecipesManager.FindMatchingRecipe(terrain, ingredients, 0f, 1f)?.ResultValue ?? 0;
            bool IsTile(long candidate) => Terrain.ExtractContents(candidate) == index && paintable.GetPaintColor(candidate) == 6;
            return identityMatches && cellMatches && IsTile(stored) && IsTile(furniture) && IsTile(drops.Single().Value)
                && IsTile(crafted) && Terrain.ExtractData(crafted) == Terrain.ExtractData({{state[5]}})
                && Terrain.ExtractData(drops.Single().Value) == Terrain.ExtractData(crafted);
            """);
        Assert.True(Assert.IsType<bool>(result));

        await GameTools.ConnectTestServer(fixture.Client, upgraded.GamePort);
        await TestWaiter.UntilAsync(async () => await fixture.Client.PushCommandAsync("FUNC " + inspect + "return identityMatches && cellMatches;") is true,
            matches => matches, TestTimeouts.LongEventually, "The client could not resolve the upgraded tile and its paint color.");
        fixture.ThrowIfAnyContextHasError();
    }

    static void CopyDirectory(string source, string destination) {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source)) {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }
        foreach (string directory in Directory.GetDirectories(source)) {
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }
    }
}
