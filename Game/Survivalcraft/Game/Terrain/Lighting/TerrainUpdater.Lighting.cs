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
            GenerateCompleteColumnSunlight(chunk, skylightValue);
        }

        void GenerateCompleteColumnSunlight(TerrainColumn column, int skyLight) {
            var blocks = Registry.Blocks;
            bool trackShaftChanges = column.TracksNetworkShaftChanges && NetworkManager.IsServerRunning;
            int highestSection = TerrainColumn.SlicesCount - 1;
            while (highestSection > 0 && column.TrySetUniformAirLight(highestSection, skyLight)) {
                highestSection--;
            }
            int highestUnbatchedY = (highestSection + 1) * TerrainColumn.SliceHeight - 1;

            // 已经熄灭的同质岩层无需逐格检查。遇到透明、带光或稠密的分段后从该处继续。
            int sealedDepth = 0;
            for (int sectionY = 0; sectionY <= highestSection; sectionY++) {
                VoxelChunk section = column.GetStoredVoxelChunk(sectionY);
                if (section == null || !section.TryGetUniformValue(out VoxelValue value)
                    || value.BlockId == BuiltInBlocks.Air || value.Light != 0
                    || blocks[value.BlockId].IsTransparent_((long)value.Packed)) {
                    break;
                }
                sealedDepth += VoxelChunk.Size;
            }

            for (int z = 0; z < TerrainColumn.Size; z++) {
                for (int x = 0; x < TerrainColumn.Size; x++) {
                    int shaftStart = TerrainColumn.CalculateCellIndex(x, 0, z);
                    int top = Math.Max(0, sealedDepth - 1);
                    for (int y = highestUnbatchedY; y >= sealedDepth; y--) {
                        long packed = column.GetCellValueFast(shaftStart + y);
                        if (Terrain.ExtractContents(packed) != BuiltInBlocks.Air) {
                            top = y;
                            break;
                        }
                        WriteCellLight(column, shaftStart + y, packed, skyLight);
                    }
                    int bottom = TerrainColumn.HeightMinusOne;
                    for (int y = sealedDepth; y < TerrainColumn.Height && y <= top + 1; y++) {
                        long packed = column.GetCellValueFast(shaftStart + y);
                        if (blocks[Terrain.ExtractContents(packed)].IsTransparent_(packed)) {
                            bottom = y;
                            break;
                        }
                        WriteCellLight(column, shaftStart + y, packed, 0);
                    }

                    int light = skyLight;
                    int lightY = top;
                    for (; light > 0 && lightY >= bottom; lightY--) {
                        int index = shaftStart + lightY;
                        long packed = column.GetCellValueFast(index);
                        int blockId = Terrain.ExtractContents(packed);
                        if (blockId != BuiltInBlocks.Air) {
                            Block block = blocks[blockId];
                            if (!block.IsTransparent_(packed) || block.Properties.Lighting.LightAttenuation >= light) {
                                break;
                            }
                            light -= block.Properties.Lighting.LightAttenuation;
                        }
                        WriteCellLight(column, index, packed, light);
                    }
                    for (int y = lightY; y >= bottom; y--) {
                        int index = shaftStart + y;
                        WriteCellLight(column, index, column.GetCellValueFast(index), 0);
                    }

                    int previousShaft = column.GetShaftValueFast(x, z);
                    int heights = Terrain.ReplaceBottomHeight(Terrain.ReplaceTopHeight(previousShaft, top), bottom);
                    heights = Terrain.ReplaceSunlightHeight(heights, Math.Min(lightY + 1, TerrainColumn.HeightMinusOne));
                    if (heights != previousShaft) {
                        column.SetShaftValueFast(x, z, heights);
                        if (trackShaftChanges) {
                            RecordNetworkShaftChange(column, x, z);
                        }
                    }
                }
            }
        }

        static void WriteCellLight(TerrainColumn column, int index, long packed, int light) {
            long updated = Terrain.ReplaceLight(packed, light);
            if (updated != packed) {
                column.SetCellValueFast(index, updated);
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
