using Engine;

namespace Game {
    public partial class PlayerData {
        public virtual Vector3 FindIntroSpawnPosition(Vector2 desiredSpawnPosition) {
            Point2 origin = new(ToSpawnCell(desiredSpawnPosition.X), ToSpawnCell(desiredSpawnPosition.Y));
            Point2 best = origin;
            float bestScore = float.NegativeInfinity;
            (int firstX, int lastX) = GetSpawnOffsets(origin.X, 30, step: 2);
            (int firstZ, int lastZ) = GetSpawnOffsets(origin.Y, 30, step: 2);
            for (int offsetX = firstX; offsetX <= lastX; offsetX += 2) {
                int x = origin.X + offsetX;
                for (int offsetZ = firstZ; offsetZ <= lastZ; offsetZ += 2) {
                    int z = origin.Y + offsetZ;
                    float score = ScoreIntroSpawnPosition(desiredSpawnPosition, x, z);
                    if (score > bestScore) {
                        bestScore = score;
                        best = new Point2(x, z);
                    }
                }
            }
            if (float.IsNegativeInfinity(bestScore) && SpawnPosition.XZ == desiredSpawnPosition && SpawnPosition.Y > 0f) {
                return SpawnPosition;
            }
            float spawnY = m_subsystemTerrain.Terrain.CalculateTopmostCellHeight(best.X, best.Y) + 1;
            spawnY += 0.01f;
            return new Vector3(best.X + 0.5f, spawnY, best.Y + 0.5f);
        }

        public virtual Vector3 FindNoIntroSpawnPosition(Vector3 desiredSpawnPosition, bool respawn) {
            Point3 origin = new(ToSpawnCell(desiredSpawnPosition.X), ToSpawnCell(desiredSpawnPosition.Y), ToSpawnCell(desiredSpawnPosition.Z));
            Point3 best = origin;
            float bestScore = float.NegativeInfinity;
            (int firstX, int lastX) = GetSpawnOffsets(origin.X, 8);
            (int firstY, int lastY) = GetSpawnOffsets(origin.Y, 8);
            (int firstZ, int lastZ) = GetSpawnOffsets(origin.Z, 8);
            for (int offsetX = firstX; offsetX <= lastX; offsetX++) {
                int x = origin.X + offsetX;
                for (int offsetY = firstY; offsetY <= lastY; offsetY++) {
                    int y = origin.Y + offsetY;
                    for (int offsetZ = firstZ; offsetZ <= lastZ; offsetZ++) {
                        int z = origin.Z + offsetZ;
                        float score = ScoreNoIntroSpawnPosition(desiredSpawnPosition, x, y, z);
                        if (score > bestScore) {
                            bestScore = score;
                            best = new Point3(x, y, z);
                        }
                    }
                }
            }
            // 等待超时后可能没有可用候选点，此时沿用传入的出生位置。
            return float.IsNegativeInfinity(bestScore)
                ? desiredSpawnPosition
                : new Vector3(best.X + 0.5f, best.Y + 0.01f, best.Z + 0.5f);
        }

        public virtual float ScoreIntroSpawnPosition(Vector2 desiredSpawnPosition, int x, int z) {
            Terrain terrain = m_subsystemTerrain.Terrain;
            BlockRegistrySnapshot registry = m_subsystemTerrain.RuntimeServices.BlockRegistry;
            int height = terrain.CalculateTopmostCellHeight(x, z);
            int shaftHeight = terrain.GetTopHeight(x, z);
            if (!TryReadSpawnCell(new Point3(x, height, z), out long ground)
                || Terrain.ExtractContents(ground) == BuiltInBlocks.Air
                || !TryReadSpawnCell(new Point3(x, height + 1, z), out _)
                || !TryReadSpawnCell(new Point3(x, height + 2, z), out long headroom)
                || (shaftHeight > height && !TryReadSpawnCell(new Point3(x, shaftHeight, z), out _))) {
                return float.NegativeInfinity;
            }

            float score = -0.01f * Vector2.Distance(new Vector2(x, z), desiredSpawnPosition);
            if (height is < 64 or > 85) {
                score -= 5f;
            }
            if (terrain.GetSeasonalTemperature(x, z) < 8) {
                score -= 5f;
            }
            if (registry.Blocks[Terrain.ExtractContents(ground)].IsTransparent_(ground)) {
                score -= 5f;
            }
            (int firstX, int lastX) = GetSpawnOffsets(x, 1);
            (int firstZ, int lastZ) = GetSpawnOffsets(z, 1);
            for (int offsetX = firstX; offsetX <= lastX; offsetX++) {
                for (int offsetZ = firstZ; offsetZ <= lastZ; offsetZ++) {
                    long clearance = headroom;
                    if (((offsetX != 0 || offsetZ != 0)
                            && !TryReadSpawnCell(new Point3(x + offsetX, height + 2, z + offsetZ), out clearance))
                        || Terrain.ExtractContents(clearance) != BuiltInBlocks.Air) {
                        score -= 1f;
                    }
                }
            }
            Vector2 oceanDirection = ComponentIntro.FindOceanDirection(m_subsystemTerrain.TerrainContentsGenerator, new Vector2(x, z));
            Vector3 rayStart = new(x, height + 1.5f, z);
            for (int k = -1; k <= 1; k++) {
                Vector3 end = rayStart + new Vector3(30f * oceanDirection.X, 5f * k, 30f * oceanDirection.Y);
                TerrainRaycastResult? hit = m_subsystemTerrain.Raycast(
                    rayStart,
                    end,
                    false,
                    true,
                    static (value, _) => Terrain.ExtractContents(value) != BuiltInBlocks.Air
                );
                if (hit is TerrainRaycastResult result) {
                    int contents = Terrain.ExtractContents(result.Value);
                    if (contents != registry.BuiltIn.Water && contents != BuiltInBlocks.Air) {
                        score -= 2f;
                    }
                }
            }
            return score;
        }

        public virtual float ScoreNoIntroSpawnPosition(Vector3 desiredSpawnPosition, int x, int y, int z) {
            if (y is int.MinValue or int.MaxValue
                || !TryReadSpawnCell(new Point3(x, y - 1, z), out long ground)
                || !TryReadSpawnCell(new Point3(x, y, z), out long feet)
                || !TryReadSpawnCell(new Point3(x, y + 1, z), out long head)) {
                return float.NegativeInfinity;
            }

            Vector3 candidate = new(x, y, z);
            float score = -0.01f * Vector3.Distance(candidate, desiredSpawnPosition);
            if (y < 1 || y >= TerrainColumn.Height - 1) {
                score -= 100f;
            }
            BlockRegistrySnapshot registry = m_subsystemTerrain.RuntimeServices.BlockRegistry;
            Block groundBlock = registry.Blocks[Terrain.ExtractContents(ground)];
            if (groundBlock.IsTransparent_(ground)) {
                score -= 10f;
            }
            if (!groundBlock.IsCollidable_(ground)) {
                score -= 10f;
            }
            if (registry.Blocks[Terrain.ExtractContents(feet)].IsCollidable_(feet)) {
                score -= 10f;
            }
            if (registry.Blocks[Terrain.ExtractContents(head)].IsCollidable_(head)) {
                score -= 10f;
            }
            foreach (PlayerData other in SubsystemPlayers.PlayersData) {
                if (other != this && Vector3.DistanceSquared(other.SpawnPosition, candidate) < 4f) {
                    score -= 1f;
                }
            }
            return score;
        }

        public virtual bool CheckIsPointInWater(Point3 p) {
            BlockRegistrySnapshot registry = m_subsystemTerrain.RuntimeServices.BlockRegistry;
            for (int y = p.Y; y > 0; y--) {
                if (!TryReadSpawnCell(new Point3(p.X, y, p.Z), out long value)) {
                    return false;
                }
                Block block = registry.Blocks[Terrain.ExtractContents(value)];
                if (block.IsCollidable_(value)) {
                    return false;
                }
                if (block is WaterBlock) {
                    return true;
                }
            }
            return false;
        }

        bool TryReadSpawnCell(Point3 cell, out long value) {
            if (m_subsystemTerrain.TerrainUpdater is TerrainUpdater updater) {
                return updater.TryGetResidentCell(cell, out value);
            }
            value = m_subsystemTerrain.Terrain.GetCellValue(cell.X, cell.Y, cell.Z);
            return true;
        }

        static int ToSpawnCell(float coordinate) => (int)Math.Clamp(Math.Floor((double)coordinate), int.MinValue, int.MaxValue);

        static (int First, int Last) GetSpawnOffsets(int coordinate, int radius, int step = 1) {
            long minimum = Math.Max(-radius, (long)int.MinValue - coordinate);
            long maximum = Math.Min(radius, (long)int.MaxValue - coordinate);
            // 裁剪后对齐原采样步长，保证同分时仍按原顺序取第一个候选点。
            int skipped = (int)((minimum + radius) % step);
            int first = (int)minimum + (skipped == 0 ? 0 : step - skipped);
            return (first, (int)maximum);
        }
    }
}
