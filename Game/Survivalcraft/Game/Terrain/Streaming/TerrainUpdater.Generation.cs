using Engine;
using Engine.Voxels;

namespace Game;

public partial class TerrainUpdater {
    void AdvanceTerrainContents(TerrainColumn column) {
        double startedAt = Time.RealTime;
        if (column.ThreadState == TerrainColumnState.NotLoaded) {
            if (!NetworkManager.IsClientRunning) {
                if (TryPrepareInitialSectionWindow(column, out bool loaded)) {
                    column.ThreadState = TerrainColumnState.InvalidLight;
                    column.IsLoaded = loaded;
                    m_statistics.LoadingCount++;
                    m_statistics.LoadingTime += Time.RealTime - startedAt;
                }
                else {
                    column.ThreadState = TerrainColumnState.InvalidContents1;
                }
            }
            column.WasUpgraded = true;
            return;
        }

        IColumnTerrainContentsGenerator generator = (IColumnTerrainContentsGenerator)m_subsystemTerrain.TerrainContentsGenerator;
        switch (column.ThreadState) {
            case TerrainColumnState.InvalidContents1:
                generator.GenerateChunkContentsPass1(column);
                column.ThreadState = TerrainColumnState.InvalidContents2;
                m_statistics.ContentsCount1++;
                m_statistics.ContentsTime1 += Time.RealTime - startedAt;
                break;
            case TerrainColumnState.InvalidContents2:
                generator.GenerateChunkContentsPass2(column);
                column.ThreadState = TerrainColumnState.InvalidContents3;
                m_statistics.ContentsCount2++;
                m_statistics.ContentsTime2 += Time.RealTime - startedAt;
                break;
            case TerrainColumnState.InvalidContents3:
                generator.GenerateChunkContentsPass3(column);
                column.PendingColumnEdits = false;
                column.ThreadState = TerrainColumnState.InvalidContents4;
                m_statistics.ContentsCount3++;
                m_statistics.ContentsTime3 += Time.RealTime - startedAt;
                break;
            case TerrainColumnState.InvalidContents4:
                FinishColumnContents(column, generator);
                column.ThreadState = TerrainColumnState.InvalidLight;
                m_statistics.ContentsCount4++;
                m_statistics.ContentsTime4 += Time.RealTime - startedAt;
                break;
        }
        column.WasUpgraded = true;
    }

    bool TryPrepareInitialSectionWindow(TerrainColumn column, out bool loaded) {
        loaded = TryLoadLocalSections(column);
        if (loaded) {
            return true;
        }
        if (m_subsystemTerrain.TerrainContentsGenerator is not StandardTerrainGenerator generator
            || generator.GetType() != typeof(StandardTerrainGenerator)
            || HasGenerationHook(nameof(ModLoader.StandardTerrainGeneratorInitialize))
            || HasGenerationHook(nameof(ModLoader.OnTerrainContentsGenerated))) {
            return false;
        }

        loaded = m_subsystemTerrain.TerrainSerializer.TryLoadCompleteColumn(column);
        return loaded || TryGenerateInitialSectionWindow(column, generator);
    }

    bool TryGenerateInitialSectionWindow(TerrainColumn column, StandardTerrainGenerator generator) {
        const uint allSections = (1u << TerrainColumn.SlicesCount) - 1;
        uint requested = column.RequestedSectionMask & allSections;
        if (generator.TGCavesAndPockets || generator.TGExtras || requested == 0 || requested == allSections) {
            return false;
        }

        using TerrainColumn prepared = new(m_terrain, column.Coords.X, column.Coords.Y);
        // 不完整的存档仍交由现有地形流程生成缺失区段并应用保存的编辑。
        if (m_subsystemTerrain.TerrainSerializer.TryLoadColumnMetadata(prepared)) {
            return false;
        }
        m_parkedSectionScratch ??= new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];
        if (!generator.TryGenerateSimpleSections(prepared, requested, m_parkedSectionScratch, out VoxelSectionArchive archive)) {
            return false;
        }

        TerrainColumn.SectionBuffer sections = default;
        for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
            sections[sectionY] = prepared.GetStoredVoxelChunk(sectionY);
        }
        lock (column.SectionMutationLock) {
            prepared.ShaftValues.CopyTo(column.ShaftValues);
            column.PublishInitialSections(requested, restored: 0, archive, sections);
        }
        return true;
    }

    static bool HasGenerationHook(string name) => ModsManager.ModHooks.TryGetValue(name, out ModsManager.ModHook hook)
        && hook.Loaders.Count != 0;

    void FinishColumnContents(TerrainColumn column, IColumnTerrainContentsGenerator generator) {
        if (!column.PendingColumnEdits) {
            generator.GenerateChunkContentsPass4(column);
            ModsManager.HookAction("OnTerrainContentsGenerated", loader => {
                loader.OnTerrainContentsGenerated(column);
                return false;
            });
            // 读取存档失败后，从恢复编辑处继续。
            column.PendingColumnEdits = true;
        }
        m_subsystemTerrain.TerrainSerializer.RestoreColumnEdits(column);
        column.PendingColumnEdits = false;
    }
}
