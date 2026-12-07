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

        public virtual void GenerateChunkLightSources(TerrainColumn chunk) {
            ModsManager.HookAction(
                "GenerateChunkLightSources",
                loader => {
                    loader.GenerateChunkLightSources(m_lightSources, chunk);
                    return false;
                }
            );
            ImmutableArray<Block> blocks = Registry.Blocks;
            for (int i = 0; i < TerrainColumn.Size; i++) {
                for (int j = 0; j < TerrainColumn.Size; j++) {
                    int topHeightFast = chunk.GetTopHeightFast(i, j);
                    int bottomHeightFast = chunk.GetBottomHeightFast(i, j);
                    int num = i + chunk.Origin.X;
                    int num2 = j + chunk.Origin.Y;
                    int k = bottomHeightFast;
                    int num3 = TerrainColumn.CalculateCellIndex(i, bottomHeightFast, j);
                    while (k <= topHeightFast) {
                        if (!CanPropagateLightInSection(chunk, k)) {
                            int nextSectionY = ((k >> VoxelChunk.SizeBits) + 1) << VoxelChunk.SizeBits;
                            num3 += nextSectionY - k;
                            k = nextSectionY;
                            continue;
                        }
                        long cellValueFast = chunk.GetCellValueFast(num3);
                        Block block = blocks[Terrain.ExtractContents(cellValueFast)];
                        if (block.Properties.Lighting.DefaultEmittedLightAmount > 0) {
                            int emittedLightAmount = block.GetEmittedLightAmount(cellValueFast);
                            if (emittedLightAmount > Terrain.ExtractLight(cellValueFast)) {
                                chunk.SetCellValueFast(num3, Terrain.ReplaceLight(cellValueFast, emittedLightAmount));
                                if (emittedLightAmount > 1) {
                                    m_lightSources.Add(new LightSource { X = num, Y = k, Z = num2, Light = emittedLightAmount });
                                }
                            }
                        }
                        k++;
                        num3++;
                    }
                    TerrainColumn chunkAtCell = m_terrain.GetColumnAtCell(num - 1, num2);
                    TerrainColumn chunkAtCell2 = m_terrain.GetColumnAtCell(num + 1, num2);
                    TerrainColumn chunkAtCell3 = m_terrain.GetColumnAtCell(num, num2 - 1);
                    TerrainColumn chunkAtCell4 = m_terrain.GetColumnAtCell(num, num2 + 1);
                    if (chunkAtCell != null
                        && chunkAtCell2 != null
                        && chunkAtCell3 != null
                        && chunkAtCell4 != null) {
                        int num4 = num - 1 - chunkAtCell.Origin.X;
                        int num5 = num2 - chunkAtCell.Origin.Y;
                        int num6 = num + 1 - chunkAtCell2.Origin.X;
                        int num7 = num2 - chunkAtCell2.Origin.Y;
                        int num8 = num - chunkAtCell3.Origin.X;
                        int num9 = num2 - 1 - chunkAtCell3.Origin.Y;
                        int num10 = num - chunkAtCell4.Origin.X;
                        int num11 = num2 + 1 - chunkAtCell4.Origin.Y;
                        int num12 = Terrain.ExtractSunlightHeight(chunkAtCell.GetShaftValueFast(num4, num5));
                        int num13 = Terrain.ExtractSunlightHeight(chunkAtCell2.GetShaftValueFast(num6, num7));
                        int num14 = Terrain.ExtractSunlightHeight(chunkAtCell3.GetShaftValueFast(num8, num9));
                        int num15 = Terrain.ExtractSunlightHeight(chunkAtCell4.GetShaftValueFast(num10, num11));
                        int num16 = MathUtils.Min(num12, num13, num14, num15);
                        int l = num16;
                        int num17 = TerrainColumn.CalculateCellIndex(i, num16, j);
                        while (l <= topHeightFast) {
                            if (!CanPropagateLightInSection(chunk, l)) {
                                int nextSectionY = ((l >> VoxelChunk.SizeBits) + 1) << VoxelChunk.SizeBits;
                                num17 += nextSectionY - l;
                                l = nextSectionY;
                                continue;
                            }
                            long cellValueFast2 = chunk.GetCellValueFast(num17);
                            Block block2 = blocks[Terrain.ExtractContents(cellValueFast2)];
                            if (block2.IsTransparent_(cellValueFast2)) {
                                int cellLightFast = chunkAtCell.GetCellLightFast(num4, l, num5);
                                int cellLightFast2 = chunkAtCell2.GetCellLightFast(num6, l, num7);
                                int cellLightFast3 = chunkAtCell3.GetCellLightFast(num8, l, num9);
                                int cellLightFast4 = chunkAtCell4.GetCellLightFast(num10, l, num11);
                                int brightestNeighbor = MathUtils.Max(cellLightFast, cellLightFast2, cellLightFast3, cellLightFast4);
                                if (VoxelLight.TryIncrease(brightestNeighbor, Terrain.ExtractLight(cellValueFast2),
                                    block2.Properties.Lighting.LightAttenuation, m_lightAttenuationWithDistance, out int num18)) {
                                    chunk.SetCellValueFast(num17, Terrain.ReplaceLight(cellValueFast2, num18));
                                    if (num18 > 1) {
                                        m_lightSources.Add(new LightSource { X = num, Y = l, Z = num2, Light = num18 });
                                    }
                                }
                            }
                            l++;
                            num17++;
                        }
                    }
                }
            }
        }

        public virtual void GenerateChunkEdgeLightSources(TerrainColumn chunk, int face) {
            ImmutableArray<Block> blocks = Registry.Blocks;
            int num = 0;
            int num2 = 0;
            int num3 = 0;
            int num4 = 0;
            TerrainColumn terrainChunk;
            switch (face) {
                case 0:
                    terrainChunk = chunk.Terrain.GetColumnAtCoords(chunk.Coords.X, chunk.Coords.Y + 1);
                    num2 = TerrainColumn.SizeMinusOne;
                    num4 = 0;
                    break;
                case 1:
                    terrainChunk = chunk.Terrain.GetColumnAtCoords(chunk.Coords.X + 1, chunk.Coords.Y);
                    num = TerrainColumn.SizeMinusOne;
                    num3 = 0;
                    break;
                case 2:
                    terrainChunk = chunk.Terrain.GetColumnAtCoords(chunk.Coords.X, chunk.Coords.Y - 1);
                    num2 = 0;
                    num4 = TerrainColumn.SizeMinusOne;
                    break;
                default:
                    terrainChunk = chunk.Terrain.GetColumnAtCoords(chunk.Coords.X - 1, chunk.Coords.Y);
                    num = 0;
                    num3 = TerrainColumn.SizeMinusOne;
                    break;
            }
            if (terrainChunk == null
                || terrainChunk.ThreadState < TerrainColumnState.InvalidPropagatedLight) {
                return;
            }
            for (int i = 0; i < TerrainColumn.Size; i++) {
                switch (face) {
                    case 0:
                        num = i;
                        num3 = i;
                        break;
                    case 1:
                        num2 = i;
                        num4 = i;
                        break;
                    case 2:
                        num = i;
                        num3 = i;
                        break;
                    default:
                        num2 = i;
                        num4 = i;
                        break;
                }
                int num5 = num + chunk.Origin.X;
                int num6 = num2 + chunk.Origin.Y;
                int bottomHeightFast = chunk.GetBottomHeightFast(num, num2);
                int num7 = TerrainColumn.CalculateCellIndex(num, 0, num2);
                int num8 = TerrainColumn.CalculateCellIndex(num3, 0, num4);
                for (int j = bottomHeightFast; j < TerrainColumn.Height; j++) {
                    if (!CanPropagateLightInSection(chunk, j)) {
                        j |= VoxelChunk.Size - 1;
                        continue;
                    }
                    long cellValueFast = chunk.GetCellValueFast(num7 + j);
                    int num9 = Terrain.ExtractContents(cellValueFast);
                    if (blocks[num9].IsTransparent_(cellValueFast)) {
                        int num10 = Terrain.ExtractLight(cellValueFast);
                        int neighborLight = Terrain.ExtractLight(terrainChunk.GetCellValueFast(num8 + j));
                        if (VoxelLight.TryIncrease(neighborLight, num10, 0, m_lightAttenuationWithDistance, out int num11)) {
                            chunk.SetCellValueFast(num7 + j, Terrain.ReplaceLight(cellValueFast, num11));
                            if (num11 > 1) {
                                m_lightSources.Add(new LightSource { X = num5, Y = j, Z = num6, Light = num11 });
                            }
                        }
                    }
                }
            }
        }

        public virtual void PropagateLightSource(int x, int y, int z, int light) {
            PropagateLightSource(m_terrain.GetColumnAtCell(x, z), x, y, z, light);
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
