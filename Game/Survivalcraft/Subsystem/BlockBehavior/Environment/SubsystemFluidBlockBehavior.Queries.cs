using Engine;
using Engine.Voxels;

namespace Game {
    public abstract partial class SubsystemFluidBlockBehavior {
        readonly Dictionary<Point2, Vector2> m_flowOffsets = [];
        double m_flowSampleTime = double.NaN;

        public float? GetSurfaceHeight(int x, int y, int z, out FluidBlock surfaceFluidBlock) =>
            FindFluidSurface(x, y, z, out surfaceFluidBlock, out _, out _);

        internal bool TryProbeSurfaceHeight(Point3 cell, out FluidBlock surfaceFluidBlock, out float? height) {
            height = FindFluidSurface(cell.X, cell.Y, cell.Z, out surfaceFluidBlock, out _, out bool known);
            return known;
        }

        float? FindFluidSurface(int x, int y, int z, out FluidBlock surfaceFluidBlock, out long surfaceValue, out bool known) {
            surfaceFluidBlock = null;
            surfaceValue = 0;
            known = unchecked((uint)y) >= TerrainColumn.HeightMinusOne;
            if (known || SubsystemTerrain.Terrain.GetColumnAtCell(x, z) is not TerrainColumn column) {
                return null;
            }

            lock (column.SectionMutationLock) {
                uint resident = TerrainUpdater.GetCollisionSectionMask(column);
                if ((resident & (1u << (y >> VoxelChunk.SizeBits))) == 0) {
                    return null;
                }

                var fluids = Registry.FluidBlocks;
                int shaft = TerrainColumn.CalculateCellIndex(x & TerrainColumn.SizeMinusOne, 0, z & TerrainColumn.SizeMinusOne);
                long current = column.GetCellValueFast(shaft + y);
                for (; y < TerrainColumn.HeightMinusOne; y++) {
                    int aboveY = y + 1;
                    if ((resident & (1u << (aboveY >> VoxelChunk.SizeBits))) == 0) {
                        return null;
                    }
                    long above = column.GetCellValueFast(shaft + aboveY);
                    if (fluids[Terrain.ExtractContents(above)] == null) {
                        known = true;
                        surfaceFluidBlock = fluids[Terrain.ExtractContents(current)];
                        if (surfaceFluidBlock == null) {
                            return null;
                        }
                        surfaceValue = current;
                        return y + surfaceFluidBlock.GetLevelHeight(FluidBlock.GetLevel(Terrain.ExtractData(current)));
                    }
                    current = above;
                }
            }
            return null;
        }

        public float? GetSurfaceHeight(int x, int y, int z) => GetSurfaceHeight(x, y, z, out FluidBlock _);

        public Vector2? CalculateFlowSpeed(int x, int y, int z, out FluidBlock surfaceBlock, out float? surfaceHeight) {
            surfaceHeight = FindFluidSurface(x, y, z, out surfaceBlock, out long surfaceValue, out _);
            if (surfaceHeight is not float height) {
                return null;
            }

            int surfaceY = (int)height;
            int contents = Terrain.ExtractContents(surfaceValue);
            int level = FluidBlock.GetLevel(Terrain.ExtractData(surfaceValue));
            int west = GetNeighborFluidLevel((long)x - 1, surfaceY, z, contents, level);
            int east = GetNeighborFluidLevel((long)x + 1, surfaceY, z, contents, level);
            int north = GetNeighborFluidLevel(x, surfaceY, (long)z - 1, contents, level);
            int south = GetNeighborFluidLevel(x, surfaceY, (long)z + 1, contents, level);
            Vector2 flow = new(Math.Sign(level - west) - Math.Sign(level - east), Math.Sign(level - north) - Math.Sign(level - south));
            if (flow.LengthSquared() > 1f) {
                flow = Vector2.Normalize(flow);
            }
            return (flow + GetFlowOffset(x, z)) * 2f;
        }

        int GetNeighborFluidLevel(long x, int y, long z, int contents, int surfaceLevel) {
            if (x is < int.MinValue or > int.MaxValue || z is < int.MinValue or > int.MaxValue) {
                return surfaceLevel;
            }
            Point3 cell = new((int)x, y, (int)z);
            long value;
            if (SubsystemTerrain.TerrainUpdater is TerrainUpdater updater) {
                if (!updater.TryGetResidentCell(cell, out value)) {
                    return surfaceLevel;
                }
            }
            else {
                value = SubsystemTerrain.Terrain.GetCellValue(cell.X, cell.Y, cell.Z);
            }
            return Terrain.ExtractContents(value) == contents ? FluidBlock.GetLevel(Terrain.ExtractData(value)) : surfaceLevel;
        }

        public Vector2? CalculateFlowSpeed(int x, int y, int z) => CalculateFlowSpeed(x, y, z, out FluidBlock _, out float? _);

        Vector2 GetFlowOffset(int x, int z) {
            double gameTime = SubsystemTime.GameTime;
            if (m_flowSampleTime != gameTime) {
                m_flowSampleTime = gameTime;
                m_flowOffsets.Clear();
            }
            Point2 cell = new(x, z);
            if (!m_flowOffsets.TryGetValue(cell, out Vector2 offset)) {
                float sampleX = x + 0.2f * (float)gameTime;
                offset.X = 0.05f * (2f * SimplexNoise.OctavedNoise(sampleX, z, 0.1f, 1, 1f, 1f) - 1f);
                offset.Y = 0.05f * (2f * SimplexNoise.OctavedNoise(sampleX + 100f, z, 0.1f, 1, 1f, 1f) - 1f);
                if (m_flowOffsets.Count < 1000) {
                    m_flowOffsets.Add(cell, offset);
                }
            }
            return offset;
        }

        public float? CalculateDistanceToFluid(Vector3 position, int radius, bool flowingFluidOnly) {
            if (radius < 0 || !float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z)) {
                return null;
            }

            int minX = (int)Math.Clamp(Math.Floor(position.X) - radius, int.MinValue, int.MaxValue);
            int maxX = (int)Math.Clamp(Math.Floor(position.X) + radius, int.MinValue, int.MaxValue);
            int minZ = (int)Math.Clamp(Math.Floor(position.Z) - radius, int.MinValue, int.MaxValue);
            int maxZ = (int)Math.Clamp(Math.Floor(position.Z) + radius, int.MinValue, int.MaxValue);
            int minY = (int)Math.Clamp(Math.Floor(position.Y) - radius, 0, TerrainColumn.HeightMinusOne - 1);
            int maxY = (int)Math.Clamp(Math.Floor(position.Y) + radius, 0, TerrainColumn.HeightMinusOne - 1);
            Point2 firstColumn = Terrain.ToChunk(minX, minZ);
            Point2 lastColumn = Terrain.ToChunk(maxX, maxZ);
            Terrain terrain = SubsystemTerrain.Terrain;
            double nearestSquared = double.PositiveInfinity;
            uint verticalSections = (uint.MaxValue >> (31 - ((maxY >> VoxelChunk.SizeBits) - (minY >> VoxelChunk.SizeBits))))
                << (minY >> VoxelChunk.SizeBits);

            for (int columnZ = firstColumn.Y; columnZ <= lastColumn.Y; columnZ++) {
                for (int columnX = firstColumn.X; columnX <= lastColumn.X; columnX++) {
                    if (terrain.GetColumnAtCoords(columnX, columnZ) is not TerrainColumn column) {
                        continue;
                    }

                    int xStart = (int)Math.Max(0, (long)minX - column.Origin.X);
                    int xEnd = (int)Math.Min(TerrainColumn.SizeMinusOne, (long)maxX - column.Origin.X);
                    int zStart = (int)Math.Max(0, (long)minZ - column.Origin.Y);
                    int zEnd = (int)Math.Min(TerrainColumn.SizeMinusOne, (long)maxZ - column.Origin.Y);
                    lock (column.SectionMutationLock) {
                        uint resident = TerrainUpdater.GetCollisionSectionMask(column);
                        uint sections = resident & verticalSections;
                        while (sections != 0) {
                            int section = System.Numerics.BitOperations.TrailingZeroCount(sections);
                            sections &= sections - 1;
                            int yStart = Math.Max(minY, section * VoxelChunk.Size);
                            int yEnd = Math.Min(maxY, (section + 1) * VoxelChunk.Size - 1);
                            for (int z = zStart; z <= zEnd; z++) {
                                double dz = position.Z - (column.Origin.Y + z + 0.5);
                                for (int x = xStart; x <= xEnd; x++) {
                                    double dx = position.X - (column.Origin.X + x + 0.5);
                                    double horizontalSquared = dx * dx + dz * dz;
                                    if (horizontalSquared >= nearestSquared) {
                                        continue;
                                    }

                                    int index = TerrainColumn.CalculateCellIndex(x, yStart, z);
                                    for (int y = yStart; y <= yEnd; y++, index++) {
                                        long value = column.GetCellValueFast(index);
                                        if (!m_fluidBlock.IsTheSameFluid(Terrain.ExtractContents(value))) {
                                            continue;
                                        }
                                        if (flowingFluidOnly && (FluidBlock.GetLevel(Terrain.ExtractData(value)) == 0
                                            || (resident & (1u << ((y + 1) >> VoxelChunk.SizeBits))) == 0
                                            || m_fluidBlock.IsTheSameFluid(Terrain.ExtractContents(column.GetCellValueFast(index + 1))))) {
                                            continue;
                                        }
                                        double dy = position.Y - (y + 1.0);
                                        nearestSquared = Math.Min(nearestSquared, horizontalSquared + dy * dy);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            return double.IsPositiveInfinity(nearestSquared) ? null : (float)Math.Sqrt(nearestSquared);
        }
    }
}
