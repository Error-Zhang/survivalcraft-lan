using Engine;
using Engine.Voxels;

namespace Game;

public partial class SubsystemWeather {
    const int LightningSearchRadius = 8;

    public virtual void UpdateLightning(float dt) {
        if (PrecipitationIntensity != 1f || !SubsystemTime.PeriodicGameTimeEvent(1.0, 0.0)) {
            return;
        }

        TerrainColumn[] columns = SubsystemTerrain.Terrain.AllocatedColumns;
        for (int attempt = 0; attempt < columns.Length; attempt++) {
            TerrainColumn column = columns[m_random.Int(0, columns.Length - 1)];
            if (column.State < TerrainColumnState.InvalidVertices1 || !m_random.Bool(m_lightningIntensity * 0.0002f)) {
                continue;
            }

            Point2 center = new(column.Origin.X + m_random.Int(0, TerrainColumn.SizeMinusOne),
                column.Origin.Y + m_random.Int(0, TerrainColumn.SizeMinusOne));
            if (FindLightningSurface(center) is Point3 target) {
                SubsystemSky.MakeLightningStrike(new Vector3(target.X, target.Y, target.Z), false);
                break;
            }
        }
    }

    internal Point3? FindLightningSurface(Point2 center) {
        int minX = (int)Math.Max(int.MinValue, (long)center.X - LightningSearchRadius);
        int maxX = (int)Math.Min(int.MaxValue, (long)center.X + LightningSearchRadius - 1);
        int minZ = (int)Math.Max(int.MinValue, (long)center.Y - LightningSearchRadius);
        int maxZ = (int)Math.Min(int.MaxValue, (long)center.Y + LightningSearchRadius - 1);
        Point2 firstColumn = Terrain.ToChunk(minX, minZ);
        Point2 lastColumn = Terrain.ToChunk(maxX, maxZ);
        Terrain terrain = SubsystemTerrain.Terrain;
        Point3? best = null;
        for (int columnX = firstColumn.X; columnX <= lastColumn.X; columnX++) {
            for (int columnZ = firstColumn.Y; columnZ <= lastColumn.Y; columnZ++) {
                if (terrain.GetColumnAtCoords(columnX, columnZ) is not TerrainColumn column) {
                    continue;
                }

                lock (column.SectionMutationLock) {
                    if (column.State < TerrainColumnState.InvalidVertices1) {
                        continue;
                    }
                    uint resident = TerrainUpdater.GetCollisionSectionMask(column);
                    int xStart = (int)Math.Max(0, (long)minX - column.Origin.X);
                    int xEnd = (int)Math.Min(TerrainColumn.SizeMinusOne, (long)maxX - column.Origin.X);
                    int zStart = (int)Math.Max(0, (long)minZ - column.Origin.Y);
                    int zEnd = (int)Math.Min(TerrainColumn.SizeMinusOne, (long)maxZ - column.Origin.Y);
                    for (int x = xStart; x <= xEnd; x++) {
                        for (int z = zStart; z <= zEnd; z++) {
                            int topY = column.GetTopHeightFast(x, z);
                            int worldX = column.Origin.X + x;
                            int worldZ = column.Origin.Y + z;
                            if (best is Point3 previous && (topY < previous.Y || topY == previous.Y
                                    && (worldX > previous.X || worldX == previous.X && worldZ >= previous.Z))) {
                                continue;
                            }
                            if ((resident & (1u << (topY >> VoxelChunk.SizeBits))) != 0
                                && column.GetCellContentsFast(x, topY, z) != BuiltInBlocks.Air) {
                                best = new Point3(worldX, topY, worldZ);
                            }
                        }
                    }
                }
            }
        }
        return best;
    }
}
