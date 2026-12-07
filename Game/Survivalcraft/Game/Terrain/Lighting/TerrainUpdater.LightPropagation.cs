using System.Collections.Immutable;
using System.Numerics;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class TerrainUpdater {
        public virtual void GenerateChunkLightSources(TerrainColumn column) {
            ModsManager.HookAction("GenerateChunkLightSources", loader => {
                loader.GenerateChunkLightSources(m_lightSources, column);
                return false;
            });

            uint resident = GetResidentSectionMask(column);
            if (resident == 0) {
                return;
            }

            ImmutableArray<Block> blocks = Registry.Blocks;
            Point2 coordinates = column.Coords;
            TerrainColumn west = m_terrain.GetColumnAtCoords(coordinates.X - 1, coordinates.Y);
            TerrainColumn east = m_terrain.GetColumnAtCoords(coordinates.X + 1, coordinates.Y);
            TerrainColumn north = m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Y - 1);
            TerrainColumn south = m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Y + 1);

            for (int x = 0; x < TerrainColumn.Size; x++) {
                TerrainColumn westColumn = x > 0 ? column : west;
                TerrainColumn eastColumn = x < TerrainColumn.SizeMinusOne ? column : east;
                int westX = (x - 1) & TerrainColumn.SizeMinusOne;
                int eastX = (x + 1) & TerrainColumn.SizeMinusOne;
                int worldX = column.Origin.X + x;

                for (int z = 0; z < TerrainColumn.Size; z++) {
                    int worldZ = column.Origin.Y + z;
                    int shaft = TerrainColumn.CalculateCellIndex(x, 0, z);
                    int top = column.GetTopHeightFast(x, z);
                    for (int y = column.GetBottomHeightFast(x, z); y <= top; y++) {
                        if ((resident & (1u << (y >> VoxelChunk.SizeBits))) == 0) {
                            y |= VoxelChunk.Size - 1;
                            continue;
                        }
                        long value = column.GetCellValueFast(shaft + y);
                        Block block = blocks[Terrain.ExtractContents(value)];
                        if (block.Properties.Lighting.DefaultEmittedLightAmount > 0) {
                            int emitted = block.GetEmittedLightAmount(value);
                            if (emitted > Terrain.ExtractLight(value)) {
                                SetLightSource(column, shaft + y, worldX, y, worldZ, value, emitted);
                            }
                        }
                    }

                    TerrainColumn northColumn = z > 0 ? column : north;
                    TerrainColumn southColumn = z < TerrainColumn.SizeMinusOne ? column : south;
                    if (westColumn == null || eastColumn == null || northColumn == null || southColumn == null) {
                        continue;
                    }

                    int northZ = (z - 1) & TerrainColumn.SizeMinusOne;
                    int southZ = (z + 1) & TerrainColumn.SizeMinusOne;
                    int daylightFloor = MathUtils.Min(
                        westColumn.GetSunlightHeightFast(westX, z),
                        eastColumn.GetSunlightHeightFast(eastX, z),
                        northColumn.GetSunlightHeightFast(x, northZ),
                        southColumn.GetSunlightHeightFast(x, southZ)
                    );
                    for (int y = daylightFloor; y <= top; y++) {
                        if ((resident & (1u << (y >> VoxelChunk.SizeBits))) == 0) {
                            y |= VoxelChunk.Size - 1;
                            continue;
                        }
                        long value = column.GetCellValueFast(shaft + y);
                        Block block = blocks[Terrain.ExtractContents(value)];
                        if (!block.IsTransparent_(value)) {
                            continue;
                        }

                        int neighborLight = MathUtils.Max(
                            westColumn.GetCellLightFast(westX, y, z),
                            eastColumn.GetCellLightFast(eastX, y, z),
                            northColumn.GetCellLightFast(x, y, northZ),
                            southColumn.GetCellLightFast(x, y, southZ)
                        );
                        if (VoxelLight.TryIncrease(neighborLight, Terrain.ExtractLight(value),
                            block.Properties.Lighting.LightAttenuation, m_lightAttenuationWithDistance, out int light)) {
                            SetLightSource(column, shaft + y, worldX, y, worldZ, value, light);
                        }
                    }
                }
            }
        }

        void SetLightSource(TerrainColumn column, int index, int x, int y, int z, long value, int light) {
            column.SetCellValueFast(index, Terrain.ReplaceLight(value, light));
            if (light > 1) {
                m_lightSources.Add(new LightSource { X = x, Y = y, Z = z, Light = light });
            }
        }

        public virtual void GenerateChunkEdgeLightSources(TerrainColumn column, int face) {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)face), 4u, nameof(face));
            Point3 offset = VoxelFace.GetOffset(face);
            TerrainColumn neighbor = m_terrain.GetColumnAtCoords(column.Coords.X + offset.X, column.Coords.Y + offset.Z);
            if (neighbor == null || neighbor.ThreadState < TerrainColumnState.InvalidPropagatedLight) {
                return;
            }

            uint candidates = GetResidentSectionMask(column) & GetResidentSectionMask(neighbor);
            if (candidates == 0) {
                return;
            }

            ImmutableArray<Block> blocks = Registry.Blocks;
            candidates = ExcludeUnchangedAirSections(column, neighbor, candidates, blocks[BuiltInBlocks.Air]);
            if (candidates == 0) {
                return;
            }
            for (int along = 0; along < TerrainColumn.Size; along++) {
                int x = offset.X == 0 ? along : offset.X > 0 ? TerrainColumn.SizeMinusOne : 0;
                int z = offset.Z == 0 ? along : offset.Z > 0 ? TerrainColumn.SizeMinusOne : 0;
                int neighborX = (x + offset.X) & TerrainColumn.SizeMinusOne;
                int neighborZ = (z + offset.Z) & TerrainColumn.SizeMinusOne;
                int worldX = column.Origin.X + x;
                int worldZ = column.Origin.Y + z;
                int shaft = TerrainColumn.CalculateCellIndex(x, 0, z);
                int neighborShaft = TerrainColumn.CalculateCellIndex(neighborX, 0, neighborZ);
                int bottom = column.GetBottomHeightFast(x, z);
                uint pending = candidates & (uint.MaxValue << (bottom >> VoxelChunk.SizeBits));
                while (pending != 0) {
                    int section = BitOperations.TrailingZeroCount(pending);
                    pending &= pending - 1;
                    int start = Math.Max(bottom, section * VoxelChunk.Size);
                    int end = (section + 1) * VoxelChunk.Size;
                    for (int y = start; y < end; y++) {
                        long value = column.GetCellValueFast(shaft + y);
                        Block block = blocks[Terrain.ExtractContents(value)];
                        if (!block.IsTransparent_(value)) {
                            continue;
                        }

                        int neighborLight = Terrain.ExtractLight(neighbor.GetCellValueFast(neighborShaft + y));
                        if (VoxelLight.TryIncrease(neighborLight, Terrain.ExtractLight(value),
                            block.Properties.Lighting.LightAttenuation, m_lightAttenuationWithDistance, out int light)) {
                            SetLightSource(column, shaft + y, worldX, y, worldZ, value, light);
                        }
                    }
                }
            }
        }

        static uint ExcludeUnchangedAirSections(TerrainColumn column, TerrainColumn neighbor, uint candidates, Block air) {
            if (air?.GetType() != typeof(AirBlock) || !air.Properties.Appearance.IsTransparent) {
                return candidates;
            }

            // 两侧均为内置空气时，同一区段的每格亮度判断相同。
            uint pending = candidates;
            while (pending != 0) {
                int section = BitOperations.TrailingZeroCount(pending);
                uint bit = 1u << section;
                pending &= ~bit;
                if (TryReadUniformAir(column.GetStoredVoxelChunk(section), out int targetLight)
                    && TryReadUniformAir(neighbor.GetStoredVoxelChunk(section), out int incomingLight)
                    && !VoxelLight.TryIncrease(incomingLight, targetLight, air.Properties.Lighting.LightAttenuation,
                        m_lightAttenuationWithDistance, out _)) {
                    candidates &= ~bit;
                }
            }
            return candidates;
        }

        static bool TryReadUniformAir(VoxelChunk section, out int light) {
            light = 0;
            if (section == null) {
                return true;
            }
            if (section.TryGetUniformValue(out VoxelValue value) && value.BlockId == BuiltInBlocks.Air && value.Data == 0) {
                light = value.Light;
                return true;
            }
            return false;
        }

        public virtual void PropagateLightSources() {
            const int maximumSourcesPerPass = 120_000;
            for (int i = 0; i < m_lightSources.Count && i < maximumSourcesPerPass; i++) {
                LightSource light = m_lightSources.Array[i];
                Point3 source = new(light.X, light.Y, light.Z);
                Point2 columnCoords = Terrain.ToChunk(source.X, source.Z);
                TerrainColumn sourceColumn = m_terrain.GetColumnAtCoords(columnCoords);
                LightNeighborhood neighborhood = new(this, sourceColumn, columnCoords);
                VoxelLight.SpreadToNeighbors(ref neighborhood, source, light.Light, Terrain.WorldHeight);
            }
        }

        readonly struct LightNeighborhood(TerrainUpdater updater, TerrainColumn sourceColumn, Point2 sourceCoordinates) : IVoxelLightNeighborhood {
            public void SpreadInto(int x, int y, int z, int sourceLight) {
                Point2 coordinates = Terrain.ToChunk(x, z);
                TerrainColumn column = coordinates == sourceCoordinates ? sourceColumn : updater.m_terrain.GetColumnAtCoords(coordinates);
                updater.PropagateLightSource(column, x, y, z, sourceLight);
            }
        }

        public virtual void PropagateLightSource(TerrainColumn column, int x, int y, int z, int light) {
            if (column == null || unchecked((uint)y) >= TerrainColumn.Height
                || (GetResidentSectionMask(column) & (1u << (y >> VoxelChunk.SizeBits))) == 0) {
                return;
            }

            int cell = TerrainColumn.CalculateCellIndex(x & TerrainColumn.SizeMinusOne, y, z & TerrainColumn.SizeMinusOne);
            long value = column.GetCellValueFast(cell);
            Block block = Registry.Blocks[Terrain.ExtractContents(value)];
            if (block.IsTransparent_(value) && VoxelLight.TryIncrease(light, Terrain.ExtractLight(value),
                block.Properties.Lighting.LightAttenuation, m_lightAttenuationWithDistance, out int propagated)) {
                SetLightSource(column, cell, x, y, z, value, propagated);
            }
        }
    }
}
