using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual void GenerateTraps(TerrainColumn chunk) => GenerateTraps(chunk, AllBaseSections);

        internal void GenerateTraps(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGExtras || sectionMask == 0) {
                return;
            }
            _ = m_subsystemTerrain.Terrain;
            Random random = new(m_seed + chunk.Coords.X + 2113 * chunk.Coords.Y);
            if (!random.Bool(0.15f)
                || !(CalculateOceanShoreDistance(chunk.Origin.X, chunk.Origin.Y) > 50f)) {
                return;
            }

            bool wholeColumn = sectionMask == AllBaseSections;
            // 最多两次选址。按区段生成时，第二次也能读到第一次在未选区段的改动。
            TrapPlacement? previousTrap = null;
            int attempts = random.Int(0, 2);
            for (int attempt = 0; attempt < attempts; attempt++) {
                int width = random.Int(2, 5);
                int length = random.Int(2, 5);
                int x = random.Int(1, TerrainColumn.Size - width - 2);
                int z = random.Int(1, TerrainColumn.Size - length - 2);
                bool withSpikes = random.Float(0f, 1f) < 0.5f;
                int depth = random.Int(3, 5);
                int surfaceY = FindTrapSurface(chunk, previousTrap, x, z, x + width, z + length);
                if (surfaceY - depth < 5) {
                    continue;
                }

                TrapPlacement trap = new(x, z, x + width, z + length, surfaceY, surfaceY - depth + 1, withSpikes);
                ApplyTrap(chunk, sectionMask, wholeColumn, random, trap);
                if (!wholeColumn) {
                    previousTrap = trap;
                }
            }
        }

        readonly record struct TrapPlacement(int X, int Z, int EndX, int EndZ, int SurfaceY, int BottomY, bool WithSpikes) {
            public bool Covers(int x, int z) => x >= X && x < EndX && z >= Z && z < EndZ;
        }

        int FindTrapSurface(TerrainColumn chunk, TrapPlacement? previousTrap, int startX, int startZ, int endX, int endZ) {
            int surfaceY = -1;
            int grass = BlockIds.Grass;
            for (int x = startX - 1; x <= endX; x++) {
                for (int z = startZ - 1; z <= endZ; z++) {
                    TrapPlacement? overlay = previousTrap is TrapPlacement trap && trap.Covers(x, z) ? trap : null;
                    int y = chunk.CalculateTopmostCellHeight(x, z);
                    if (overlay is TrapPlacement overlayTrap) {
                        y = Math.Max(y, overlayTrap.SurfaceY);
                        while (y > 0 && GetTrapCellContents(chunk, overlay, x, y, z) == BuiltInBlocks.Air) {
                            y--;
                        }
                    }
                    int lowerLimit = Math.Max(y - 20, 5);
                    while (y >= lowerLimit && GetTrapCellContents(chunk, overlay, x, y, z) != grass) {
                        y--;
                    }
                    if ((surfaceY >= 0 && surfaceY != y) || GetTrapCellContents(chunk, overlay, x, y, z) != grass) {
                        return -1;
                    }
                    surfaceY = y;
                }
            }
            return surfaceY;
        }

        int GetTrapCellContents(TerrainColumn chunk, TrapPlacement? overlay, int x, int y, int z) {
            if (overlay is not TrapPlacement trap || y < trap.BottomY || y > trap.SurfaceY) {
                return chunk.GetCellContentsFast(x, y, z);
            }
            if (y == trap.SurfaceY) {
                return BlockIds.GrassTrap;
            }
            return y == trap.BottomY && trap.WithSpikes ? BlockIds.SpikedPlank : BuiltInBlocks.Air;
        }

        void ApplyTrap(TerrainColumn chunk, uint sectionMask, bool wholeColumn, Random random, TrapPlacement trap) {
            long cover = Terrain.MakeBlockValue(BlockIds.GrassTrap);
            bool writeCover = Writes(trap.SurfaceY);
            bool writeSpikes = Writes(trap.BottomY);
            for (int x = trap.X; x < trap.EndX; x++) {
                for (int z = trap.Z; z < trap.EndZ; z++) {
                    for (int y = trap.SurfaceY - 1; y >= trap.BottomY; y--) {
                        if (Writes(y)) {
                            chunk.SetCellValueFast(x, y, z, BuiltInBlocks.Air);
                        }
                    }
                    if (writeCover) {
                        chunk.SetCellValueFast(x, trap.SurfaceY, z, cover);
                    }
                    if (trap.WithSpikes) {
                        int data = SpikedPlankBlock.SetSpikesState(0, random.Float(0f, 1f) < 0.33f);
                        if (writeSpikes) {
                            chunk.SetCellValueFast(x, trap.BottomY, z, Terrain.MakeBlockValue(BlockIds.SpikedPlank, 0, data));
                        }
                    }
                }
            }

            bool Writes(int y) => wholeColumn || (sectionMask & (1u << (y >> VoxelChunk.SizeBits))) != 0;
        }

        public virtual void GenerateGraves(TerrainColumn chunk) => GenerateGraves(chunk, AllBaseSections);

        internal void GenerateGraves(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGExtras || sectionMask == 0) {
                return;
            }

            Random random = new((int)MathUtils.Hash((uint)(m_seed + chunk.Coords.X + 10323 * chunk.Coords.Y)));
            if (!(random.Float(0f, 1f) < 0.033f) || !(CalculateOceanShoreDistance(chunk.Origin.X, chunk.Origin.Y) > 10f)) {
                return;
            }

            GraveColumn column = new(chunk, sectionMask);
            if (random.Int(0, 1) == 0) {
                return;
            }

            int centerX = random.Int(6, 9);
            int centerZ = random.Int(6, 9);
            int attempts = random.Bool(0.2f) ? random.Int(6, 20) : random.Int(1, 5);
            bool plainGraves = random.Bool(0.5f);
            for (int attempt = 0; attempt < attempts; attempt++) {
                int x = centerX + random.Int(-4, 4);
                int z = centerZ + random.Int(-4, 4);
                int surfaceY = column.GetTopmostHeight(x, z);
                if (surfaceY is < 10 or > 246) {
                    continue;
                }

                int startingFace = random.Int(0, 3);
                for (int direction = 0; direction < 4; direction++) {
                    int face = (direction + startingFace) % 4;
                    Point3 forward = CellFace.FaceToPoint3(face);
                    if (!CanPlaceGrave(in column, x, surfaceY, z, forward)) {
                        continue;
                    }

                    column.TrackOmittedWrites = attempt + 1 < attempts;
                    PlaceGrave(ref column, random, x, surfaceY, z, face, forward, plainGraves);
                    break;
                }
            }
        }

        bool CanPlaceGrave(in GraveColumn column, int x, int surfaceY, int z, Point3 forward) {
            int minX = x - (forward.X < 0 ? 2 : 1);
            int maxX = x + (forward.X > 0 ? 2 : 1);
            int minZ = z - (forward.Z < 0 ? 2 : 1);
            int maxZ = z + (forward.Z > 0 ? 2 : 1);
            for (int checkX = minX; checkX <= maxX; checkX++) {
                for (int y = surfaceY - 2; y <= surfaceY + 2; y++) {
                    for (int checkZ = minZ; checkZ <= maxZ; checkZ++) {
                        int contents = column.GetContents(checkX, y, checkZ);
                        bool obstructed = y > surfaceY
                            ? m_registry.Blocks[contents].Properties.Physics.IsCollidable
                            : contents != BlockIds.Grass && contents != BlockIds.Dirt && contents != BlockIds.Sand
                                && contents != BlockIds.Granite && contents != BlockIds.Sandstone;
                        if (obstructed) {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        void PlaceGrave(ref GraveColumn column, Random random, int x, int surfaceY, int z, int face, Point3 forward, bool plainGraves) {
            int variant = random.Int(0, 7);
            int gravestoneData = GravestoneBlock.SetVariant(GravestoneBlock.SetRotation(0, face % 2), variant);
            long? lining = null;
            int stairs = BlockIds.StoneStairs;
            int slab = BlockIds.StoneSlab;
            if (variant >= 4 && !plainGraves) {
                int support = column.GetContents(x, surfaceY, z);
                if (support == BlockIds.Sand || support == BlockIds.Sandstone) {
                    lining = Terrain.MakeBlockValue(BlockIds.Sandstone);
                    stairs = BlockIds.SandstoneStairs;
                    slab = BlockIds.SandstoneSlab;
                }
                else if (random.Float(0f, 1f) < 0.5f) {
                    lining = Terrain.MakeBlockValue(BlockIds.Granite);
                }
                else {
                    lining = Terrain.MakeBlockValue(BlockIds.Basalt);
                    stairs = BlockIds.BasaltStairs;
                    slab = BlockIds.BasaltSlab;
                }
            }

            bool raised = lining.HasValue && random.Bool(0.33f);
            float borderRoll = random.Float(0f, 1f);
            float decorationRoll = random.Float(0f, 1f);
            int firstOffset = random.Int(-1, 0);
            int lastOffset = random.Int(1, 2);
            int gravestoneY = surfaceY + (raised ? 2 : 1);
            int liningY = gravestoneY - 1;
            int treasureY = gravestoneY - 2;
            Point3 side = new(-forward.Z, 0, forward.X);
            int sideFace = CellFace.Point3ToFace(side);
            column.SetCell(x, gravestoneY, z, Terrain.MakeBlockValue(BlockIds.Gravestone, 0, gravestoneData));

            for (int offset = firstOffset; offset <= lastOffset; offset++) {
                int graveX = x + forward.X * offset;
                int graveZ = z + forward.Z * offset;
                bool middle = offset is 0 or 1;
                if (middle) {
                    column.SetCell(graveX, treasureY, graveZ, Terrain.MakeBlockValue(BlockIds.TreasureGenerator));
                    if (lining.HasValue) {
                        column.SetCell(graveX, liningY, graveZ, lining.Value);
                        if (offset == 1) {
                            long decoration = GetGraveDecoration(decorationRoll, face);
                            if (decoration != BuiltInBlocks.Air) {
                                column.SetCell(graveX, gravestoneY, graveZ, decoration);
                            }
                        }
                    }
                }

                if (!raised) {
                    continue;
                }

                int endFace = offset == -1 ? CellFace.OppositeFace(face) : face;
                if (borderRoll < 0.3f) {
                    long left = Terrain.MakeBlockValue(stairs, 0, StairsBlock.SetRotation(0, sideFace));
                    long right = Terrain.MakeBlockValue(stairs, 0, StairsBlock.SetRotation(0, CellFace.OppositeFace(sideFace)));
                    column.SetCell(graveX + side.X, liningY, graveZ + side.Z, left);
                    column.SetCell(graveX - side.X, liningY, graveZ - side.Z, right);
                    if (!middle) {
                        column.SetCell(graveX, liningY, graveZ, Terrain.MakeBlockValue(stairs, 0, StairsBlock.SetRotation(0, endFace)));
                    }
                }
                else if (borderRoll < 0.4f) {
                    long slabValue = Terrain.MakeBlockValue(slab);
                    column.SetCell(graveX + side.X, liningY, graveZ + side.Z, slabValue);
                    column.SetCell(graveX - side.X, liningY, graveZ - side.Z, slabValue);
                    if (!middle) {
                        column.SetCell(graveX, liningY, graveZ, slabValue);
                    }
                }
                else if (borderRoll < 0.6f) {
                    if (middle) {
                        column.SetCell(graveX + side.X, liningY, graveZ + side.Z, Terrain.MakeBlockValue(BlockIds.Torch, 0, sideFace));
                        column.SetCell(graveX - side.X, liningY, graveZ - side.Z,
                            Terrain.MakeBlockValue(BlockIds.Torch, 0, CellFace.OppositeFace(sideFace)));
                    }
                    else {
                        column.SetCell(graveX, liningY, graveZ, Terrain.MakeBlockValue(BlockIds.Torch, 0, endFace));
                    }
                }
            }
        }

        long GetGraveDecoration(float roll, int face) => roll switch {
            < 0.2f => Terrain.MakeBlockValue(BlockIds.RedFlower),
            < 0.3f => Terrain.MakeBlockValue(BlockIds.PurpleFlower),
            < 0.4f => Terrain.MakeBlockValue(BlockIds.WhiteFlower),
            < 0.5f => Terrain.MakeBlockValue(BlockIds.Torch, 0, 4),
            < 0.6f => Terrain.MakeBlockValue(BlockIds.JackOLantern, 0, CellFace.OppositeFace(face)),
            _ => BuiltInBlocks.Air
        };

        struct GraveColumn {
            readonly TerrainColumn m_chunk;
            readonly uint m_sectionMask;
            readonly bool m_wholeColumn;
            Dictionary<int, int> m_omittedContents;
            short[] m_omittedTop;

            public GraveColumn(TerrainColumn chunk, uint sectionMask) {
                m_chunk = chunk;
                m_sectionMask = sectionMask;
                m_wholeColumn = sectionMask == AllBaseSections;
            }

            public bool TrackOmittedWrites { get; set; }

            public readonly int GetContents(int x, int y, int z) {
                if (m_omittedContents != null && m_omittedContents.TryGetValue(TerrainColumn.CalculateCellIndex(x, y, z), out int contents)) {
                    return contents;
                }
                return m_chunk.GetCellContentsFast(x, y, z);
            }

            public readonly int GetTopmostHeight(int x, int z) {
                int y = m_chunk.CalculateTopmostCellHeight(x, z);
                int omittedTop = m_omittedTop?[x + z * TerrainColumn.Size] ?? 0;
                if (omittedTop > 0) {
                    y = Math.Max(y, omittedTop);
                    while (y > 0 && GetContents(x, y, z) == BuiltInBlocks.Air) {
                        y--;
                    }
                }
                return y;
            }

            public void SetCell(int x, int y, int z, long value) {
                if (m_wholeColumn || (m_sectionMask & (1u << (y >> VoxelChunk.SizeBits))) != 0) {
                    m_chunk.SetCellValueFast(x, y, z, value);
                }
                else if (TrackOmittedWrites) {
                    // 选址只读取方块编号。记录未实际写入的墓穴方块，参与下一次选址。
                    m_omittedContents ??= new();
                    m_omittedContents[TerrainColumn.CalculateCellIndex(x, y, z)] = Terrain.ExtractContents(value);
                    m_omittedTop ??= new short[TerrainColumn.Size * TerrainColumn.Size];
                    int shaft = x + z * TerrainColumn.Size;
                    m_omittedTop[shaft] = (short)Math.Max(m_omittedTop[shaft], y);
                }
            }
        }

        public virtual void GenerateCairns(TerrainColumn chunk) => GenerateCairns(chunk, AllBaseSections);

        internal void GenerateCairns(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (sectionMask == 0) {
                return;
            }

            const int minimumY = 190;
            int candidateY = minimumY;
            Point2 candidate = default;
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    if (chunk.GetCellContentsFast(x, candidateY, z) == BuiltInBlocks.Air) {
                        continue;
                    }
                    for (int y = candidateY + 1; y < TerrainColumn.Height; y++) {
                        if (chunk.GetCellContentsFast(x, y, z) == BuiltInBlocks.Air) {
                            candidateY = y;
                            candidate = new Point2(x, z);
                            break;
                        }
                    }
                }
            }
            // 边缘竖列同样参与高度比较。只在最终候选处检查边界和区段掩码。
            if (candidate.X > 0 && candidate.X < TerrainColumn.SizeMinusOne
                && candidate.Y > 0 && candidate.Y < TerrainColumn.SizeMinusOne
                && (sectionMask & (1u << (candidateY >> VoxelChunk.SizeBits))) != 0) {
                int data = Math.Clamp((int)(4f * MathUtils.LinearStep(minimumY, TerrainColumn.Height, candidateY)), 0, 3);
                chunk.SetCellValueFast(candidate.X, candidateY, candidate.Y, Terrain.MakeBlockValue(BlockIds.Cairn, 0, data));
            }
        }
    }
}
