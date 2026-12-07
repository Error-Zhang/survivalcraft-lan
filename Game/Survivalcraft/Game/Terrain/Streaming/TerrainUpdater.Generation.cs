using Engine;

namespace Game;

public partial class TerrainUpdater {
    void AdvanceTerrainContents(TerrainColumn column) {
        double startedAt = Time.RealTime;
        if (column.ThreadState == TerrainColumnState.NotLoaded) {
            if (!NetworkManager.IsClientRunning) {
                if (TryLoadLocalSections(column)) {
                    column.ThreadState = TerrainColumnState.InvalidLight;
                    column.IsLoaded = true;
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
