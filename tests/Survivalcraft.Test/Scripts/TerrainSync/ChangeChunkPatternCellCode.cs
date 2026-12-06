var terrain = Game.GameManager.Project.FindSubsystem<Game.SubsystemTerrain>();
int chunkX = __CHUNK_X__;
int chunkZ = __CHUNK_Z__;
int sampleY = __SAMPLE_Y__;
int x = (chunkX << Game.TerrainColumn.SizeBits) + 6;
int z = (chunkZ << Game.TerrainColumn.SizeBits) + 2;
long value = Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Glass, 0, (1 << 17) | 9);

terrain.ChangeCell(x, sampleY, z, value);

long actual = terrain.Terrain.GetCellValue(x, sampleY, z);
return string.Format(
    System.Globalization.CultureInfo.InvariantCulture,
    "chunkX={0};chunkZ={1};sampleY={2};value={3};contents={4};data={5}",
    chunkX,
    chunkZ,
    sampleY,
    Game.Terrain.ReplaceLight(actual, 0),
    Game.Terrain.ExtractContents(actual),
    Game.Terrain.ExtractData(actual));
