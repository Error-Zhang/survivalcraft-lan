using System.Globalization;
using System.Text.Json;
using Xunit;

namespace Survivalcraft.Test;

public sealed class LocalVerticalTerrainStreamingTest(GameFixture fixture) : IClassFixture<GameFixture> {
    private const int MarkerY = 66;
    private const int LowAltitude = 72;
    private const int HighAltitude = 244;
    private const int MarkerData = (1 << 17) | 37;

    [Theory]
    [InlineData("FlatContinent", false)]
    [InlineData("Continent", false)]
    [InlineData("Continent", true)]
    public async Task WorldRestoresEditedSectionAfterVerticalEviction(string generationMode, bool customColumn) {
        GameContext game = fixture.Server;
        string worldName = customColumn ? "Vertical streaming custom column" : $"Vertical streaming {generationMode}";
        await game.PushCommandAsync("EXEC " + $$"""
            GameManager.DisposeProject();
            SettingsManager.VisibilityRange = 64;
            var world = WorldsManager.CreateWorld(new WorldSettings {
                Name = "{{worldName}}",
                Seed = "flat-vertical-reload",
                GameMode = GameMode.Creative,
                EnvironmentBehaviorMode = EnvironmentBehaviorMode.Static,
                TerrainGenerationMode = TerrainGenerationMode.{{generationMode}},
                TerrainLevel = 64,
                OpenToLan = false
            });
            ScreensManager.SwitchScreen("GameLoading", world, null);
            """);
        Assert.True(await game.WaitLogAsync("Entered screen \"Player\""), game.GetRecentLogText());
        await game.PushCommandAsync("CLICK_WIDGET PlayButton");
        Assert.True(await game.WaitLogAsync("Entered screen \"Game\""), game.GetRecentLogText());
        Assert.True(await TerrainSyncTools.WaitForMainPlayerAsync(game), "本地主玩家尚未生成。");
        Assert.True(await game.PushCommandAsync("FUNC " + $$"""
            var terrain = GameManager.Project.FindSubsystem<SubsystemTerrain>();
            return terrain.TerrainUpdater != null
                && !GameManager.IsNetworkProject && !NetworkManager.IsServerRunning;
            """) is true, "用例需要运行本地按高度加载的世界。");

        JsonElement column = Assert.IsType<JsonElement>(await game.PushCommandAsync("FUNC " + """
            var players = GameManager.Project.FindSubsystem<SubsystemPlayers>();
            var position = players.ComponentPlayers.Single(p => p.PlayerData.IsMainPlayer).ComponentBody.Position;
            int x = (Terrain.ToCell(position.X) >> TerrainColumn.SizeBits) << TerrainColumn.SizeBits;
            int z = (Terrain.ToCell(position.Z) >> TerrainColumn.SizeBits) << TerrainColumn.SizeBits;
            return new { X = x + 8, Z = z + 8 };
            """));
        int x = column.GetProperty("X").GetInt32();
        int z = column.GetProperty("Z").GetInt32();

        JsonElement before = await MoveAndInspectAsync(game, x, z, LowAltitude, """
            long expected = Terrain.MakeBlockValue(BuiltInBlocks.Granite, 0, markerData);
            terrain.ChangeCell(x, markerY, z, expected);
            long actual = Terrain.ReplaceLight(terrain.Terrain.GetCellValue(x, markerY, z), 0);
            return new { MarkerResident = markerResident, Expected = expected, Actual = actual };
            """);
        Assert.True(before.GetProperty("MarkerResident").GetBoolean(), before.GetRawText());
        long value = before.GetProperty("Expected").GetInt64();
        Assert.Equal(value, before.GetProperty("Actual").GetInt64());

        JsonElement high = await MoveAndInspectAsync(game, x, z, HighAltitude, """
            var section = new Point3(x >> TerrainColumn.SizeBits, altitude >> TerrainColumn.SizeBits, z >> TerrainColumn.SizeBits);
            bool highResident = updater.IsLocalSectionLoaded(section);
            bool saved = terrain.TerrainSerializer.TryLoadSection(markerSection, out var storedSection) && storedSection != null;
            long stored = saved
                ? (long)storedSection.GetCell(x & (TerrainColumn.Size - 1), markerY & (TerrainColumn.Size - 1), z & (TerrainColumn.Size - 1)).Packed
                : 0;
            bool hasLocation = updater.UpdateLocations.TryGetValue(player.PlayerData.PlayerIndex, out var location);
            return new {
                MarkerResident = markerResident,
                HighResident = highResident,
                Saved = saved,
                Stored = stored,
                BodyY = body.Position.Y,
                CameraY = camera.ViewPosition.Y,
                ActiveY = hasLocation ? location.Position.Y : (float?)null,
                ActiveVisibility = hasLocation ? location.VisibilityDistance : (float?)null,
                ActiveContent = hasLocation ? location.ContentDistance : (float?)null,
                TerrainGenerator = terrain.TerrainContentsGenerator.GetType().Name,
                IsNetworkProject = GameManager.IsNetworkProject
            };
            """);
        Assert.True(high.GetProperty("HighResident").GetBoolean(), high.GetRawText());
        if (customColumn) {
            Assert.Equal("TestColumnTerrainGenerator", high.GetProperty("TerrainGenerator").GetString());
        }
        Assert.False(high.GetProperty("MarkerResident").GetBoolean(), high.GetRawText());
        Assert.True(high.GetProperty("Saved").GetBoolean(), high.GetRawText());
        Assert.Equal(value, high.GetProperty("Stored").GetInt64());

        JsonElement restored = await MoveAndInspectAsync(game, x, z, LowAltitude, """
            long actual = Terrain.ReplaceLight(terrain.Terrain.GetCellValue(x, markerY, z), 0);
            return new { MarkerResident = markerResident, Actual = actual, Data = Terrain.ExtractData(actual) };
            """);
        Assert.True(restored.GetProperty("MarkerResident").GetBoolean(), restored.GetRawText());
        Assert.Equal(value, restored.GetProperty("Actual").GetInt64());
        Assert.Equal(MarkerData, restored.GetProperty("Data").GetInt32());
        fixture.ThrowIfAnyContextHasError();
    }

    private static async Task<JsonElement> MoveAndInspectAsync(GameContext game, int x, int z, int altitude, string inspect) {
        string move = string.Create(CultureInfo.InvariantCulture, $$"""
            int x = {{x}};
            int z = {{z}};
            int altitude = {{altitude}};
            int markerY = {{MarkerY}};
            int markerData = {{MarkerData}};
            var project = GameManager.Project;
            var terrain = project.FindSubsystem<SubsystemTerrain>();
            var player = project.FindSubsystem<SubsystemPlayers>().ComponentPlayers.Single(p => p.PlayerData.IsMainPlayer);
            var body = player.ComponentBody;
            body.Position = new Vector3(x + 0.5f, altitude, z + 0.5f);
            body.Velocity = Vector3.Zero;
            body.IsGravityEnabled = false;
            player.ComponentLocomotion.IsCreativeFlyEnabled = true;
            player.ComponentCreatureModel.Update(0f);
            var camera = player.GameWidget.ActiveCamera;
            camera.Update(0f);
            var updater = terrain.TerrainUpdater;
            updater.SetUpdateLocation(player.PlayerData.PlayerIndex, body.Position, 64f, 64f);
            updater.UpdateFullySynchronously();
            var markerSection = new Point3(x >> TerrainColumn.SizeBits, markerY >> TerrainColumn.SizeBits, z >> TerrainColumn.SizeBits);
            bool markerResident = updater.IsLocalSectionLoaded(markerSection);
            """);
        return Assert.IsType<JsonElement>(await game.PushCommandAsync("FUNC " + move + Environment.NewLine + inspect));
    }
}
