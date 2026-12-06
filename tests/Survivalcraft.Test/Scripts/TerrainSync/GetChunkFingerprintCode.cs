var project = Game.GameManager.Project;
var terrain = project.FindSubsystem<Game.SubsystemTerrain>();
int chunkX = __CHUNK_X__;
int chunkZ = __CHUNK_Z__;
int sampleY = __SAMPLE_Y__;
int firstSection = sampleY >> Game.TerrainColumn.SizeBits;
int lastSection = (sampleY + 2) >> Game.TerrainColumn.SizeBits;
var chunk = terrain.Terrain.GetColumnAtCoords(chunkX, chunkZ);

if (chunk == null || (Game.GameManager.IsNetworkProject
    && (!terrain.TerrainUpdater.IsNetworkSectionLoaded(new Engine.Point3(chunkX, firstSection, chunkZ))
    || !terrain.TerrainUpdater.IsNetworkSectionLoaded(new Engine.Point3(chunkX, lastSection, chunkZ))))) {
    return string.Format(
        System.Globalization.CultureInfo.InvariantCulture,
        "chunkX={0};chunkZ={1};loaded=False",
        chunkX,
        chunkZ);
}

static long HashNormalizedCells(Game.TerrainColumn chunk, int firstSection, int lastSection) {
    unchecked {
        const ulong prime = 1099511628211;
        ulong hash = 14695981039346656037;
        int firstY = firstSection * Game.TerrainColumn.Size;
        int endY = (lastSection + 1) * Game.TerrainColumn.Size;
        for (int z = 0; z < Game.TerrainColumn.Size; z++) {
            for (int x = 0; x < Game.TerrainColumn.Size; x++) {
                for (int y = firstY; y < endY; y++) {
                    ulong value = (ulong)Game.Terrain.ReplaceLight(chunk.GetCellValueFast(x, y, z), 0);
                    for (int shift = 0; shift < 64; shift += 8) {
                        hash = (hash ^ (byte)(value >> shift)) * prime;
                    }
                }
            }
        }
        return (long)hash;
    }
}

static int HashValues(int[] values) {
    unchecked {
        int hash = (int)2166136261;
        for (int i = 0; i < Game.TerrainColumn.Size * Game.TerrainColumn.Size; i++) {
            hash = (hash ^ values[i]) * 16777619;
        }
        return hash;
    }
}

long v1 = chunk.GetCellValueFast(1, sampleY, 1);
long v2 = chunk.GetCellValueFast(6, sampleY, 2);
long v3 = chunk.GetCellValueFast(10, sampleY + 1, 9);
long v4 = chunk.GetCellValueFast(14, sampleY + 2, 14);

return string.Format(
    System.Globalization.CultureInfo.InvariantCulture,
    "chunkX={0};chunkZ={1};loaded=True;threadState={2};state={3};sampleY={4};cellsHash={5};shaftsHash={6};v1={7};v2={8};v3={9};v4={10};c1={11};c2={12};c3={13};c4={14};d1={15};d2={16};d3={17};d4={18}",
    chunkX,
    chunkZ,
    chunk.ThreadState,
    chunk.State,
    sampleY,
    HashNormalizedCells(chunk, firstSection, lastSection),
    HashValues(chunk.Shafts),
    Game.Terrain.ReplaceLight(v1, 0),
    Game.Terrain.ReplaceLight(v2, 0),
    Game.Terrain.ReplaceLight(v3, 0),
    Game.Terrain.ReplaceLight(v4, 0),
    Game.Terrain.ExtractContents(v1),
    Game.Terrain.ExtractContents(v2),
    Game.Terrain.ExtractContents(v3),
    Game.Terrain.ExtractContents(v4),
    Game.Terrain.ExtractData(v1),
    Game.Terrain.ExtractData(v2),
    Game.Terrain.ExtractData(v3),
    Game.Terrain.ExtractData(v4));
