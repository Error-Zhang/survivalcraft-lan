using System.Collections.Immutable;
using System.Numerics;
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

    
        void RefreshSectionSunlight(TerrainColumn column, uint residentSections, int skyLight) {
            if (residentSections == 0) {
                return;
            }
            var blocks = Registry.Blocks;
            bool trackShaftChanges = column.TracksNetworkShaftChanges && NetworkManager.IsServerRunning;
            VoxelSectionArchive archive = column.ParkedSections;
            Block air = blocks[BuiltInBlocks.Air];
            bool plainAirTransmitsSky = air?.GetType() == typeof(AirBlock) && air.Properties.Appearance.IsTransparent
                && air.Properties.Lighting.LightAttenuation == 0;
            uint archivedAirSections = plainAirTransmitsSky ? GetParkedAirSections(archive, residentSections) : 0;
            int highestUnbatchedSection = BatchOpenSkySections(column, residentSections, skyLight, plainAirTransmitsSky, archivedAirSections);
            int lowestResidentSection = BitOperations.TrailingZeroCount(residentSections);
            Span<VoxelValue> archivedShaft = stackalloc VoxelValue[VoxelChunk.Size];
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    int originalSunlight = column.GetSunlightHeightFast(x, z);
                    int originalTop = column.GetTopHeightFast(x, z);
                    int firstCell = TerrainColumn.CalculateCellIndex(x, 0, z);
                    int incomingLight = skyLight;
                    int highestResidentBlock = -1;
                    for (int section = highestUnbatchedSection; section >= lowestResidentSection; section--) {
                        int bottom = section << VoxelChunk.SizeBits;
                        int top = bottom + VoxelChunk.Size - 1;
                        uint bit = 1u << section;
                        if ((residentSections & bit) == 0) {
                            if ((archivedAirSections & bit) != 0) {
                                continue;
                            }
                            if (archive != null && archive.TryCopyShaft(section, x, z, archivedShaft)) {
                                // 暂存的分段仍会吸收天光。只读当前竖列，无需恢复整个区段。
                                for (int y = VoxelChunk.Size - 1; y >= 0; y--) {
                                    VoxelValue value = archivedShaft[y];
                                    Block block = blocks[value.BlockId];
                                    incomingLight = VoxelLight.AttenuateSkyLight(incomingLight, block.IsTransparent_((long)value.Packed),
                                        block.Properties.Lighting.LightAttenuation);
                                }
                            }
                            else if (bottom < originalSunlight) {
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

        static uint GetParkedAirSections(VoxelSectionArchive archive, uint residentSections) {
            if (archive == null) {
                return 0;
            }

            uint airSections = 0;
            for (int section = TerrainColumn.SlicesCount - 1; section >= 0; section--) {
                uint bit = 1u << section;
                if ((residentSections & bit) == 0 && archive.TryGetUniformValue(section, out VoxelValue value)
                    && value.BlockId == BuiltInBlocks.Air && value.Data == 0) {
                    airSections |= bit;
                }
            }
            return airSections;
        }

        static int BatchOpenSkySections(TerrainColumn column, uint residentSections, int skyLight, bool plainAirTransmitsSky,
            uint archivedAirSections) {
            int section = TerrainColumn.SlicesCount - 1;
            if (unchecked((uint)skyLight) > VoxelValue.MaximumLight || !plainAirTransmitsSky) {
                return section;
            }

            int maximumSunlightHeight = -1;
            for (; section >= 0; section--) {
                uint bit = 1u << section;
                if ((residentSections & bit) != 0) {
                    if (!column.TrySetUniformAirLight(section, skyLight)) {
                        break;
                    }
                    continue;
                }
                if ((archivedAirSections & bit) != 0) {
                    continue;
                }
                if (column.ParkedSections != null) {
                    break;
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
