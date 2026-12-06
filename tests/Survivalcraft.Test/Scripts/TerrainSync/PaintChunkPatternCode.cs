var project = Game.GameManager.Project;
var terrain = project.FindSubsystem<Game.SubsystemTerrain>();
var players = project.FindSubsystem<Game.SubsystemPlayers>();
var player = players.ComponentPlayers.First(p => p.PlayerData.IsMainPlayer);
var basePosition = player.ComponentBody.Position;

int chunkX = Game.Terrain.ToCell(basePosition.X) >> Game.TerrainColumn.SizeBits;
int chunkZ = Game.Terrain.ToCell(basePosition.Z) >> Game.TerrainColumn.SizeBits;
int sampleY = System.Math.Clamp(Game.Terrain.ToCell(basePosition.Y) + 3, 4, Game.TerrainColumn.Height - 4);
int originX = chunkX << Game.TerrainColumn.SizeBits;
int originZ = chunkZ << Game.TerrainColumn.SizeBits;
var center = new Engine.Vector3(originX + 8f, sampleY, originZ + 8f);

terrain.TerrainUpdater.SetUpdateLocation(9000, center, 0f, 24f);
terrain.TerrainUpdater.UpdateFullySynchronously();
var chunk = terrain.Terrain.GetColumnAtCoords(chunkX, chunkZ);
if (chunk == null || chunk.ThreadState < Game.TerrainColumnState.InvalidVertices1) {
    throw new System.InvalidOperationException($"目标区块未生成地形和光照：{chunkX},{sampleY},{chunkZ}。");
}

long marker = Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Granite, 0, (1 << 17) | 2);
terrain.ChangeCell(originX + 1, sampleY, originZ + 1, marker);
terrain.ChangeCell(originX + 6, sampleY, originZ + 2, Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Basalt, 0, 5));
terrain.ChangeCell(originX + 10, sampleY + 1, originZ + 9, Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Dirt, 0, 0));
terrain.ChangeCell(originX + 14, sampleY + 2, originZ + 14, Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Sand, 0, 0));
terrain.TerrainUpdater.UpdateFullySynchronously();
if (Game.Terrain.ReplaceLight(terrain.Terrain.GetCellValue(originX + 1, sampleY, originZ + 1), 0) != marker) {
    throw new System.InvalidOperationException($"测试方块未写入：{originX + 1},{sampleY},{originZ + 1}。");
}

return string.Format(
    System.Globalization.CultureInfo.InvariantCulture,
    "chunkX={0};chunkZ={1};sampleY={2};x1={3};z1={4}",
    chunkX,
    chunkZ,
    sampleY,
    originX + 1,
    originZ + 1);
