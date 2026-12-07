using System.Runtime.CompilerServices;
using System.Collections.Immutable;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class TerrainUpdater {
        void AdvanceSunlight(TerrainColumn column, int skylightValue) {
            double startedAt = Time.RealTime;
            lock (column.SectionMutationLock) {
                GenerateChunkSunLightAndHeight(column, skylightValue);
            }
            column.ThreadState = TerrainColumnState.InvalidPropagatedLight;
            column.WasUpgraded = true;
            m_statistics.LightCount++;
            m_statistics.LightTime += Time.RealTime - startedAt;
        }

        void AdvancePropagatedLight(TerrainColumn column, int skylightValue) {
            if (AdvanceNeighborBefore(column, TerrainColumnState.InvalidPropagatedLight, skylightValue)) {
                return;
            }

            double startedAt = Time.RealTime;
            m_lightSources.Count = 0;
            GenerateChunkLightSources(column);
            for (int edge = 0; edge < 4; edge++) {
                GenerateChunkEdgeLightSources(column, edge);
            }
            m_statistics.LightSourcesCount++;
            m_statistics.LightSourcesTime += Time.RealTime - startedAt;

            startedAt = Time.RealTime;
            PropagateLightSources();
            if (!NetworkManager.IsClientRunning) {
                ParkSectionsAfterGeneration(column);
            }
            column.ThreadState = TerrainColumnState.InvalidVertices1;
            column.WasUpgraded = true;
            m_statistics.LightPropagateCount++;
            m_statistics.LightSourceInstancesCount += m_lightSources.Count;
            m_statistics.LightPropagateTime += Time.RealTime - startedAt;
        }

        public virtual void GenerateChunkSunLightAndHeight(TerrainColumn chunk, int skylightValue) {
            if (NetworkManager.IsClientRunning || chunk.UsesLocalSectionStreaming) {
                RefreshPendingFlatShaftTops(chunk);
                RefreshSectionSunlight(chunk, GetResidentSectionMask(chunk), skylightValue);
                return;
            }
            ImmutableArray<Block> blocks = Registry.Blocks;
            bool trackShaftChanges = chunk.TracksNetworkShaftChanges && NetworkManager.IsServerRunning;
            // 从世界顶部向下批量设置空气分段的天光。
            int highestSection = TerrainColumn.SlicesCount - 1;
            while (highestSection > 0 && chunk.TrySetUniformAirLight(highestSection, skylightValue)) {
                highestSection--;
            }
            int highestCellY = (highestSection + 1) * TerrainColumn.SliceHeight - 1;
            for (int i = 0; i < TerrainColumn.Size; i++) {
                for (int j = 0; j < TerrainColumn.Size; j++) {
                    int num = 0;
                    int num2 = TerrainColumn.HeightMinusOne;
                    int num4 = highestCellY;
                    int num5 = TerrainColumn.CalculateCellIndex(i, highestCellY, j);
                    while (num4 >= 0) {
                        long cellValueFast = chunk.GetCellValueFast(num5);
                        if (Terrain.ExtractContents(cellValueFast) != BuiltInBlocks.Air) {
                            num = num4;
                            break;
                        }
                        cellValueFast = Terrain.ReplaceLight(cellValueFast, skylightValue);
                        chunk.SetCellValueFast(num5, cellValueFast);
                        num4--;
                        num5--;
                    }
                    num4 = 0;
                    num5 = TerrainColumn.CalculateCellIndex(i, 0, j);
                    while (num4 < TerrainColumn.Height && num4 <= num + 1) {
                        long cellValueFast2 = chunk.GetCellValueFast(num5);
                        int num6 = Terrain.ExtractContents(cellValueFast2);
                        if (blocks[num6].IsTransparent_(cellValueFast2)) {
                            num2 = num4;
                            break;
                        }
                        cellValueFast2 = Terrain.ReplaceLight(cellValueFast2, 0);
                        chunk.SetCellValueFast(num5, cellValueFast2);
                        num4++;
                        num5++;
                    }
                    int num7 = skylightValue;
                    num4 = num;
                    num5 = TerrainColumn.CalculateCellIndex(i, num, j);
                    if (num7 > 0) {
                        while (num4 >= num2) {
                            long cellValueFast3 = chunk.GetCellValueFast(num5);
                            int num8 = Terrain.ExtractContents(cellValueFast3);
                            if (num8 != BuiltInBlocks.Air) {
                                Block block = blocks[num8];
                                if (!block.IsTransparent_(cellValueFast3)
                                    || block.Properties.Lighting.LightAttenuation >= num7) {
                                    break;
                                }
                                num7 -= block.Properties.Lighting.LightAttenuation;
                            }
                            cellValueFast3 = Terrain.ReplaceLight(cellValueFast3, num7);
                            chunk.SetCellValueFast(num5, cellValueFast3);
                            num4--;
                            num5--;
                        }
                    }
                    int num3 = num4 + 1;
                    while (num4 >= num2) {
                        long cellValueFast4 = chunk.GetCellValueFast(num5);
                        cellValueFast4 = Terrain.ReplaceLight(cellValueFast4, 0);
                        chunk.SetCellValueFast(num5, cellValueFast4);
                        num4--;
                        num5--;
                    }
                    int previousShaft = chunk.GetShaftValueFast(i, j);
                    int heights = Terrain.ReplaceBottomHeight(Terrain.ReplaceTopHeight(previousShaft, num), num2);
                    heights = Terrain.ReplaceSunlightHeight(heights, Math.Min(num3, TerrainColumn.HeightMinusOne));
                    if (heights != previousShaft) {
                        chunk.SetShaftValueFast(i, j, heights);
                        if (trackShaftChanges) {
                            RecordNetworkShaftChange(chunk, i, j);
                        }
                    }
                }
            }
        }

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

            uint resident = GetResidentSectionMask(column) & GetResidentSectionMask(neighbor);
            if (resident == 0) {
                return;
            }

            ImmutableArray<Block> blocks = Registry.Blocks;
            for (int along = 0; along < TerrainColumn.Size; along++) {
                int x = offset.X == 0 ? along : offset.X > 0 ? TerrainColumn.SizeMinusOne : 0;
                int z = offset.Z == 0 ? along : offset.Z > 0 ? TerrainColumn.SizeMinusOne : 0;
                int neighborX = (x + offset.X) & TerrainColumn.SizeMinusOne;
                int neighborZ = (z + offset.Z) & TerrainColumn.SizeMinusOne;
                int worldX = column.Origin.X + x;
                int worldZ = column.Origin.Y + z;
                int shaft = TerrainColumn.CalculateCellIndex(x, 0, z);
                int neighborShaft = TerrainColumn.CalculateCellIndex(neighborX, 0, neighborZ);
                for (int y = column.GetBottomHeightFast(x, z); y < TerrainColumn.Height; y++) {
                    if ((resident & (1u << (y >> VoxelChunk.SizeBits))) == 0) {
                        y |= VoxelChunk.Size - 1;
                        continue;
                    }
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

        public virtual void PropagateLightSources() {
            for (int i = 0; i < m_lightSources.Count && i < 120000; i++) {
                LightSource lightSource = m_lightSources.Array[i];
                int light = lightSource.Light;
                int x = lightSource.X;
                int y = lightSource.Y;
                int z = lightSource.Z;
                int num2 = x & TerrainColumn.SizeMinusOne;
                int num3 = z & TerrainColumn.SizeMinusOne;
                TerrainColumn chunkAtCell = m_terrain.GetColumnAtCell(x, z);
                if (num2 == 0) {
                    PropagateLightSource(m_terrain.GetColumnAtCell(x - 1, z), x - 1, y, z, light);
                }
                else {
                    PropagateLightSource(chunkAtCell, x - 1, y, z, light);
                }
                if (num2 == TerrainColumn.SizeMinusOne) {
                    PropagateLightSource(m_terrain.GetColumnAtCell(x + 1, z), x + 1, y, z, light);
                }
                else {
                    PropagateLightSource(chunkAtCell, x + 1, y, z, light);
                }
                if (num3 == 0) {
                    PropagateLightSource(m_terrain.GetColumnAtCell(x, z - 1), x, y, z - 1, light);
                }
                else {
                    PropagateLightSource(chunkAtCell, x, y, z - 1, light);
                }
                if (num3 == TerrainColumn.SizeMinusOne) {
                    PropagateLightSource(m_terrain.GetColumnAtCell(x, z + 1), x, y, z + 1, light);
                }
                else {
                    PropagateLightSource(chunkAtCell, x, y, z + 1, light);
                }
                if (y > 0) {
                    PropagateLightSource(chunkAtCell, x, y - 1, z, light);
                }
                if (y < TerrainColumn.HeightMinusOne) {
                    PropagateLightSource(chunkAtCell, x, y + 1, z, light);
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public virtual void PropagateLightSource(TerrainColumn chunk, int x, int y, int z, int light) {
            if (chunk != null && CanPropagateLightInSection(chunk, y)) {
                int num = TerrainColumn.CalculateCellIndex(x & TerrainColumn.SizeMinusOne, y, z & TerrainColumn.SizeMinusOne);
                long cellValueFast = chunk.GetCellValueFast(num);
                int num2 = Terrain.ExtractContents(cellValueFast);
                Block block = Registry.Blocks[num2];
                if (block.IsTransparent_(cellValueFast)) {
                    if (VoxelLight.TryIncrease(light, Terrain.ExtractLight(cellValueFast), block.Properties.Lighting.LightAttenuation,
                        m_lightAttenuationWithDistance, out int num3)) {
                        if (num3 > 1) {
                            m_lightSources.Add(new LightSource { X = x, Y = y, Z = z, Light = num3 });
                        }
                        chunk.SetCellValueFast(num, Terrain.ReplaceLight(cellValueFast, num3));
                    }
                }
            }
        }

        static bool CanPropagateLightInSection(TerrainColumn chunk, int y) =>
            (GetResidentSectionMask(chunk) & (1u << (y >> VoxelChunk.SizeBits))) != 0;
    
        void RefreshSectionSunlight(TerrainColumn column, uint residentSections, int skyLight) {
            var blocks = Registry.Blocks;
            bool trackShaftChanges = column.TracksNetworkShaftChanges && NetworkManager.IsServerRunning;
            int highestUnbatchedSection = BatchOpenSkySections(column, residentSections, skyLight, blocks[BuiltInBlocks.Air]);
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    int originalSunlight = column.GetSunlightHeightFast(x, z);
                    int originalTop = column.GetTopHeightFast(x, z);
                    int firstCell = TerrainColumn.CalculateCellIndex(x, 0, z);
                    int incomingLight = skyLight;
                    int highestResidentBlock = -1;
                    for (int section = highestUnbatchedSection; section >= 0; section--) {
                        int bottom = section << VoxelChunk.SizeBits;
                        int top = bottom + VoxelChunk.Size - 1;
                        if ((residentSections & (1u << section)) == 0) {
                            if (bottom < originalSunlight) {
                                incomingLight = 0;
                            }
                            continue;
                        }
                        for (int y = top; y >= bottom; y--) {
                            int index = firstCell + y;
                            long packed = column.GetCellValueFast(index);
                            int blockId = Terrain.ExtractContents(packed);
                            if (highestResidentBlock < 0 && blockId != BuiltInBlocks.Air) {
                                highestResidentBlock = y;
                            }
                            Block block = blocks[blockId];
                            incomingLight = VoxelLight.AttenuateSkyLight(incomingLight, block.IsTransparent_(packed),
                                block.Properties.Lighting.LightAttenuation);
                            if (Terrain.ExtractLight(packed) != incomingLight) {
                                column.SetCellValueFast(index, Terrain.ReplaceLight(packed, incomingLight));
                            }
                        }
                    }
                    int newTop = Math.Max(highestResidentBlock, 0);
                    if (!column.UsesLocalSectionStreaming || newTop == originalTop) {
                        continue;
                    }
                    if (newTop < originalTop) {
                        // 只有确认新旧顶高之间无遗漏，才能降低顶高。全空时检查到列底。
                        int firstSection = newTop >> VoxelChunk.SizeBits;
                        int lastSection = originalTop >> VoxelChunk.SizeBits;
                        uint required = (uint.MaxValue >> (31 - (lastSection - firstSection))) << firstSection;
                        if ((residentSections & required) != required
                            && !TryFindTopAcrossParkedSections(column.ParkedSections, residentSections, highestResidentBlock, x, z, out newTop)) {
                            continue;
                        }
                    }
                    if (newTop == originalTop) {
                        continue;
                    }
                    if (trackShaftChanges) {
                        RecordNetworkShaftChange(column, x, z);
                    }
                    column.SetTopHeightFast(x, z, newTop);
                }
            }
        }

        static int BatchOpenSkySections(TerrainColumn column, uint residentSections, int skyLight, Block air) {
            int section = TerrainColumn.SlicesCount - 1;
            if (residentSections == 0 || unchecked((uint)skyLight) > VoxelValue.MaximumLight
                || air?.GetType() != typeof(AirBlock) || !air.Properties.Appearance.IsTransparent
                || air.Properties.Lighting.LightAttenuation != 0) {
                return section;
            }

            int maximumSunlightHeight = -1;
            for (; section >= 0; section--) {
                if ((residentSections & (1u << section)) != 0) {
                    if (!column.TrySetUniformAirLight(section, skyLight)) {
                        break;
                    }
                    continue;
                }
                if (skyLight == 0) {
                    continue;
                }

                // 缺失分段可能截断部分竖列的天光，此时交回逐列计算。
                if (maximumSunlightHeight < 0) {
                    maximumSunlightHeight = 0;
                    for (int z = 0; z < TerrainColumn.Size; z++) {
                        for (int x = 0; x < TerrainColumn.Size; x++) {
                            maximumSunlightHeight = Math.Max(maximumSunlightHeight, column.GetSunlightHeightFast(x, z));
                        }
                    }
                }
                if ((section << VoxelChunk.SizeBits) < maximumSunlightHeight) {
                    break;
                }
            }
            return section;
        }

        static bool TryFindTopAcrossParkedSections(VoxelSectionArchive archive, uint residentSections,
            int highestResidentBlock, int localX, int localZ, out int topHeight) {
            topHeight = Math.Max(highestResidentBlock, 0);
            if (archive == null) {
                return false;
            }

            // 暂存记录也能证明更高的区块是否为空。遇到未知区块时保留旧顶高。
            int highestResidentSection = highestResidentBlock >> VoxelChunk.SizeBits;
            for (int section = TerrainColumn.SlicesCount - 1; section > highestResidentSection; section--) {
                if ((residentSections & (1u << section)) != 0) {
                    continue;
                }
                if (!archive.TryFindTopmostBlock(section, localX, localZ, out int localY)) {
                    return false;
                }
                if (localY >= 0) {
                    topHeight = (section << VoxelChunk.SizeBits) + localY;
                    return true;
                }
            }
            return true;
        }

    }
}
