using Engine;

namespace Game {
    public partial class SubsystemWeather {
        public virtual void FreezeThawAndDepositSnow(TerrainColumn chunk, float freezeProbability, float thawProbability, bool forceDepositSnow) {
            if (NetworkManager.IsClientRunning) {
                return;
            }
            m_shuffledOrder ??= Enumerable.Range(0, TerrainColumn.Size * TerrainColumn.Size).ToArray();
            m_shuffledOrder.RandomShuffle(i => m_random.Int(i));
            TerrainUpdater updater = SubsystemTerrain.TerrainUpdater;
            BlockRegistrySnapshot registry = SubsystemTerrain.RuntimeServices.BlockRegistry;
            foreach (int shaft in m_shuffledOrder) {
                int localX = shaft & TerrainColumn.SizeMinusOne;
                int localZ = shaft >> TerrainColumn.SizeBits;
                Point3 surface = new(chunk.Origin.X + localX, chunk.GetTopHeightFast(localX, localZ), chunk.Origin.Y + localZ);
                PrecipitationShaftInfo precipitation = GetPrecipitationShaftInfo(surface.X, surface.Z);
                bool frozen = precipitation.Type == PrecipitationType.Snow;
                // 区块暂时缺失时也消耗该地表列本轮的概率判定。
                if (!m_random.Bool(frozen ? freezeProbability : thawProbability)
                    || !updater.TryGetResidentCell(surface, out long surfaceValue)) {
                    continue;
                }

                if (!frozen) {
                    ThawSurface(updater, registry, surface, surfaceValue);
                    continue;
                }

                int contents = Terrain.ExtractContents(surfaceValue);
                if (contents == registry.BuiltIn.Water
                    && SubsystemTerrain.TerrainContentsGenerator.CalculateOceanShoreDistance(surface.X, surface.Z) > -35f) {
                    if (HasResidentIceSupport(updater, registry, surface)) {
                        SubsystemTerrain.TryChangeCell(surface, Terrain.MakeBlockValue(registry.BuiltIn.Ice), expectedValue: surfaceValue);
                    }
                    continue;
                }

                Point3 above = surface + Point3.UnitY;
                if ((!forceDepositSnow && !(precipitation.Intensity > 0.5f)) || above.Y >= TerrainColumn.HeightMinusOne) {
                    continue;
                }
                long snow = Terrain.MakeBlockValue(registry.BuiltIn.Snow);
                if (SubsystemSnowBlockBehavior.CanSupportSnow(registry, surfaceValue)) {
                    if ((contents != registry.BuiltIn.Ice || ShaftHasSnowOnIce(surface.X, surface.Z))
                        && updater.TryGetResidentCell(above, out long aboveValue)
                        && Terrain.ExtractContents(aboveValue) == BuiltInBlocks.Air) {
                        SubsystemTerrain.TryChangeCell(above, snow, expectedValue: aboveValue);
                    }
                }
                else if (SubsystemSnowBlockBehavior.CanBeReplacedBySnow(registry, surfaceValue)) {
                    SubsystemTerrain.TryChangeCell(surface, snow, expectedValue: surfaceValue);
                }
            }
        }

        private static bool HasResidentIceSupport(TerrainUpdater updater, BlockRegistrySnapshot registry, Point3 surface) {
            for (int face = 0; face < 4; face++) {
                CellFace side = new(surface.X, surface.Y, surface.Z, face);
                if (side.TryGetAdjacentPoint(out Point3 neighbor) && updater.TryGetResidentCell(neighbor, out long value)) {
                    int contents = Terrain.ExtractContents(value);
                    if (contents != BuiltInBlocks.Air && registry.FluidBlocks[contents] == null) {
                        return true;
                    }
                }
            }
            return false;
        }

        private void ThawSurface(TerrainUpdater updater, BlockRegistrySnapshot registry, Point3 surface, long value) {
            while (surface.Y > 0) {
                int contents = Terrain.ExtractContents(value);
                bool isSnow = contents == registry.BuiltIn.Snow;
                if (!isSnow && contents != registry.BuiltIn.Ice) {
                    return;
                }
                if (!SubsystemTerrain.TryDestroyCell(0, surface, 0, isSnow, true, expectedValue: value)) {
                    return;
                }
                surface -= Point3.UnitY;
                if (surface.Y <= 0 || !updater.TryGetResidentCell(surface, out value)) {
                    return;
                }
            }
        }
    }
}
