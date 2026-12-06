var project = Game.GameManager.Project;
var terrain = project.FindSubsystem<Game.SubsystemTerrain>();
var players = project.FindSubsystem<Game.SubsystemPlayers>();
var player = players.ComponentPlayers.FirstOrDefault(p => p.PlayerData.IsMainPlayer) ?? players.ComponentPlayers.FirstOrDefault();
var basePosition = player?.ComponentBody.Position ?? players.GlobalSpawnPosition;

int chunkX = Game.Terrain.ToCell(basePosition.X) >> Game.TerrainColumn.SizeBits;
int chunkZ = Game.Terrain.ToCell(basePosition.Z) >> Game.TerrainColumn.SizeBits;
int originX = (chunkX << Game.TerrainColumn.SizeBits) + 8;
int originZ = (chunkZ << Game.TerrainColumn.SizeBits) + 8;
int sampleY = System.Math.Clamp(Game.Terrain.ToCell(basePosition.Y) + 2, 10, Game.TerrainColumn.Height - 10);

var center = new Engine.Vector3(originX + 0.5f, sampleY, originZ + 0.5f);
terrain.TerrainUpdater.SetUpdateLocation(9001, center, 0f, 24f);
terrain.TerrainUpdater.UpdateFullySynchronously();

long graniteValue = Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Granite, 0, 0);
long sandValue = Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Sand, 0, 0);

// Base floor below support
terrain.ChangeCell(originX, sampleY - 2, originZ, graniteValue);
// Support block
terrain.ChangeCell(originX, sampleY - 1, originZ, graniteValue);
// Sand block
terrain.ChangeCell(originX, sampleY, originZ, sandValue);
terrain.TerrainUpdater.UpdateFullySynchronously();

return string.Format(
    System.Globalization.CultureInfo.InvariantCulture,
    "x={0};y={1};z={2};supportValue={3};sandValue={4}",
    originX,
    sampleY,
    originZ,
    graniteValue,
    sandValue);
