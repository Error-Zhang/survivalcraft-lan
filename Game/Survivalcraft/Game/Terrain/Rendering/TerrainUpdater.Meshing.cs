using System.Collections.Immutable;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class TerrainUpdater {
        void AdvanceGeometry(TerrainColumn column, int skylightValue, bool publish) {
            if (!publish) {
                if (AdvanceNeighborBefore(column, TerrainColumnState.InvalidVertices1, skylightValue)) {
                    return;
                }
            }

            double startedAt;
            TerrainColumnGeometry mesh = column.GetOrCreateGeometry();
            lock (mesh) {
                if (!publish) {
                    CalculateChunkSliceContentsHashes(column);
                    mesh.HasNewMesh = false;
                }
                startedAt = Time.RealTime;
                GenerateChunkVertices(column, publish ? 1 : 0);
                ModsManager.HookAction("GenerateChunkVertices", loader => {
                    loader.GenerateChunkVertices(column, true);
                    return !publish;
                });
                if (publish) {
                    mesh.HasNewMesh = true;
                }
            }

            column.ThreadState = publish ? TerrainColumnState.Valid : TerrainColumnState.InvalidVertices2;
            column.WasUpgraded = true;
            double elapsed = Time.RealTime - startedAt;
            if (publish) {
                ChunkUpdates++;
                m_statistics.VerticesCount2++;
                m_statistics.VerticesTime2 += elapsed;
            }
            else {
                m_statistics.VerticesCount1++;
                m_statistics.VerticesTime1 += elapsed;
            }
        }

        public virtual void GenerateChunkVertices(TerrainColumn chunk, int stage) {
            TerrainColumnGeometry mesh = chunk.GetOrCreateGeometry();
            ImmutableArray<Block> blocks = Registry.Blocks;
            m_subsystemTerrain.BlockGeometryGenerator.ResetCache();
            TerrainColumn chunkAtCoords1 = m_terrain.GetColumnAtCoords(chunk.Coords.X - 1, chunk.Coords.Y - 1);
            TerrainColumn chunkAtCoords2 = m_terrain.GetColumnAtCoords(chunk.Coords.X, chunk.Coords.Y - 1);
            TerrainColumn chunkAtCoords3 = m_terrain.GetColumnAtCoords(chunk.Coords.X + 1, chunk.Coords.Y - 1);
            TerrainColumn chunkAtCoords4 = m_terrain.GetColumnAtCoords(chunk.Coords.X - 1, chunk.Coords.Y);
            TerrainColumn chunkAtCoords5 = m_terrain.GetColumnAtCoords(chunk.Coords.X + 1, chunk.Coords.Y);
            TerrainColumn chunkAtCoords6 = m_terrain.GetColumnAtCoords(chunk.Coords.X - 1, chunk.Coords.Y + 1);
            TerrainColumn chunkAtCoords7 = m_terrain.GetColumnAtCoords(chunk.Coords.X, chunk.Coords.Y + 1);
            TerrainColumn chunkAtCoords8 = m_terrain.GetColumnAtCoords(chunk.Coords.X + 1, chunk.Coords.Y + 1);
            int num1 = 0;
            int num2 = 0;
            int num3 = TerrainColumn.Size;
            int num4 = TerrainColumn.Size;
            if (chunkAtCoords4 == null) {
                ++num1;
            }
            if (chunkAtCoords2 == null) {
                ++num2;
            }
            if (chunkAtCoords5 == null) {
                --num3;
            }
            if (chunkAtCoords7 == null) {
                --num4;
            }
            for (int index = 0; index < TerrainColumn.SlicesCount; ++index) {
                if (index % 2 == stage && (chunk.VisibleSectionMask & (1u << index)) != 0) {
                    int generateHash = mesh.GeneratedContentsHashes[index];
                    if (generateHash != 0
                        && generateHash == mesh.ContentsHashes[index]) {
                        m_statistics.SkippedSlices++;
                        continue;
                    }
                    mesh.InvalidateSection(index);
                    ++m_statistics.GeneratedSlices;
                    TerrainGeometry geometry = mesh.Sections[index];
                    if (geometry == null) {
                        geometry = new TerrainGeometry(m_subsystemAnimatedTextures.AnimatedBlocksTexture);
                        mesh.Sections[index] = geometry;
                    }
                    geometry.ClearGeometry();
                    for (int x1 = num1; x1 < num3; ++x1) {
                        for (int z1 = num2; z1 < num4; ++z1) {
                            switch (x1) {
                                case 0:
                                    if ((z1 == 0 && chunkAtCoords1 == null)
                                        || (z1 == TerrainColumn.SizeMinusOne && chunkAtCoords6 == null)) {
                                        break;
                                    }
                                    goto default;
                                case TerrainColumn.SizeMinusOne:
                                    if ((z1 == 0 && chunkAtCoords3 == null)
                                        || (z1 == TerrainColumn.SizeMinusOne && chunkAtCoords8 == null)) {
                                        break;
                                    }
                                    goto default;
                                default:
                                    int x2 = x1 + chunk.Origin.X;
                                    int z2 = z1 + chunk.Origin.Y;
                                    int x2_1 = MathUtils.Min(
                                        chunk.GetBottomHeightFast(x1, z1) - 1,
                                        MathUtils.Min(
                                            m_terrain.GetBottomHeight(x2 - 1, z2),
                                            m_terrain.GetBottomHeight(x2 + 1, z2),
                                            m_terrain.GetBottomHeight(x2, z2 - 1),
                                            m_terrain.GetBottomHeight(x2, z2 + 1)
                                        )
                                    );
                                    int x2_2 = chunk.GetTopHeightFast(x1, z1) + 1;
                                    int num5 = MathUtils.Max(TerrainColumn.SliceHeight * index, x2_1, 1);
                                    int num6 = MathUtils.Min(TerrainColumn.SliceHeight * (index + 1), x2_2, byte.MaxValue);
                                    int cellIndex = TerrainColumn.CalculateCellIndex(x1, 0, z1);
                                    for (int y = num5; y < num6; ++y) {
                                        long cellValueFast = chunk.GetCellValueFast(cellIndex + y);
                                        int contents = Terrain.ExtractContents(cellValueFast);
                                        if (contents != BuiltInBlocks.Air) {
                                            blocks[contents]
                                                .GenerateTerrainVertices(
                                                    m_subsystemTerrain.BlockGeometryGenerator,
                                                    geometry,
                                                    cellValueFast,
                                                    x2,
                                                    y,
                                                    z2
                                                );
                                        }
                                    }
                                    break;
                            }
                        }
                    }
                    mesh.GeneratedContentsHashes[index] = mesh.ContentsHashes[index];
                }
            }
        }

        public virtual void CalculateChunkSliceContentsHashes(TerrainColumn chunk) {
            double realTime = Time.RealTime;
            int[] sectionHashes = chunk.GetOrCreateGeometry().ContentsHashes;
            int hash1 = 1;
            hash1 += m_terrain.SeasonTemperature;
            hash1 *= 31;
            hash1 += m_terrain.SeasonHumidity;
            hash1 *= 31;
            for (int i = 0; i < TerrainColumn.SlicesCount; i++) {
                sectionHashes[i] = (chunk.VisibleSectionMask & (1u << i)) != 0 ? hash1 : 0;
            }
            int startOriginX = chunk.Origin.X - 1;
            int endOriginX = chunk.Origin.X + TerrainColumn.Size + 1;
            int startOriginY = chunk.Origin.Y - 1;
            int endOriginY = chunk.Origin.Y + TerrainColumn.Size + 1;
            for (int originX = startOriginX; originX < endOriginX; originX++) {
                for (int originY = startOriginY; originY < endOriginY; originY++) {
                    TerrainColumn chunkAtCell = m_terrain.GetColumnAtCell(originX, originY);
                    if (chunkAtCell != null) {
                        int x = originX & TerrainColumn.SizeMinusOne;
                        int z = originY & TerrainColumn.SizeMinusOne;
                        int shaftValueFast = chunkAtCell.GetShaftValueFast(x, z);
                        int topHeight = Terrain.ExtractTopHeight(shaftValueFast);
                        int bottomHeight = Terrain.ExtractBottomHeight(shaftValueFast);
                        int neighborBottomHeight1 = x > 0
                            ? chunkAtCell.GetBottomHeightFast(x - 1, z)
                            : m_terrain.GetBottomHeight(originX - 1, originY);
                        int neighborBottomHeight2 = z > 0
                            ? chunkAtCell.GetBottomHeightFast(x, z - 1)
                            : m_terrain.GetBottomHeight(originX, originY - 1);
                        int neighborBottomHeight3 = x < TerrainColumn.SizeMinusOne
                            ? chunkAtCell.GetBottomHeightFast(x + 1, z)
                            : m_terrain.GetBottomHeight(originX + 1, originY);
                        int neighborBottomHeight4 = z < TerrainColumn.SizeMinusOne
                            ? chunkAtCell.GetBottomHeightFast(x, z + 1)
                            : m_terrain.GetBottomHeight(originX, originY + 1);
                        int minBottomHeight = MathUtils.Min(
                            MathUtils.Min(neighborBottomHeight1, neighborBottomHeight2, neighborBottomHeight3, neighborBottomHeight4),
                            bottomHeight - 1
                        );
                        int topHeight2 = topHeight + 2;
                        minBottomHeight = MathUtils.Max(minBottomHeight, 0);
                        topHeight2 = MathUtils.Min(topHeight2, TerrainColumn.Height);
                        int startSlice = MathUtils.Max((minBottomHeight - 1) / TerrainColumn.SliceHeight, 0);
                        int endSlice = MathUtils.Min((topHeight2 + 1) / TerrainColumn.SliceHeight, TerrainColumn.SlicesCount - 1);
                        int hash2 = 1;
                        hash2 += Terrain.ExtractTemperature(shaftValueFast);
                        hash2 *= 31;
                        hash2 += Terrain.ExtractHumidity(shaftValueFast);
                        hash2 *= 31;
                        for (int slice = startSlice; slice <= endSlice; slice++) {
                            if ((chunk.VisibleSectionMask & (1u << slice)) == 0) {
                                continue;
                            }
                            int hash3 = hash2;
                            int startY = MathUtils.Max(slice * TerrainColumn.SliceHeight - 1, minBottomHeight);
                            int endY = MathUtils.Min(slice * TerrainColumn.SliceHeight + TerrainColumn.SliceHeight + 1, topHeight2);
                            int cellIndex = TerrainColumn.CalculateCellIndex(x, startY, z);
                            int endCellIndex = cellIndex + endY - startY;
                            while (cellIndex < endCellIndex) {
                                hash3 += chunkAtCell.GetCellValueFast(cellIndex++).GetHashCode();
                                hash3 *= 31;
                            }
                            hash3 += startY;
                            hash3 *= 31;
                            sectionHashes[slice] += hash3;
                        }
                    }
                }
            }
            double realTime2 = Time.RealTime;
            m_statistics.HashCount++;
            m_statistics.HashTime += realTime2 - realTime;
        }

    }
}
