using System.Xml.Linq;
using Engine;
using GameEntitySystem;
using TemplatesDatabase;
using XmlUtilities;

namespace Game;

public static partial class GameManager {
    static volatile ProjectSave m_pendingProjectSave;

    [ThreadStatic]
    static bool m_writingProjectSave;

    public static bool IsSavingProjectToStorage { get; private set; }

    public static void SaveProject(bool waitForCompletion, bool showErrorDialog) =>
        SaveProject(waitForCompletion, showErrorDialog, TerrainSavePurpose.Deterministic);

    public static void SaveProject(bool waitForCompletion) =>
        SaveProject(waitForCompletion, showErrorDialog: false);

    internal static void SaveProject(bool waitForCompletion, bool showErrorDialog, TerrainSavePurpose purpose) {
        if (m_writingProjectSave || IsSavingProjectToStorage || m_disposingProject || IsNetworkProject || m_project is not Project project) {
            return;
        }

        double started = Time.RealTime;
        string directory = project.FindSubsystem<SubsystemGameInfo>(throwOnError: true).DirectoryName;
        // 先完成上一次的项目 XML，再开始收集会写地形的下一份快照。
        WaitForPendingProjectSave();
        ProjectData data;
        IsSavingProjectToStorage = true;
        try {
            data = CaptureProjectDataForSave(project, purpose);
            RemoveRemotePlayerEntitiesFromStorageSave(project, data);
        }
        finally {
            IsSavingProjectToStorage = false;
        }
        if (!ReferenceEquals(project, m_project)) {
            return;
        }

        Task completion = Task.Run(() => SaveProjectSnapshot(project, data, directory, showErrorDialog));
        m_pendingProjectSave = new ProjectSave(directory, completion);
        if (waitForCompletion) {
            completion.GetAwaiter().GetResult();
        }
        Log.Verbose(string.Format(LanguageControl.Get(fName, "4"), Math.Round((Time.RealTime - started) * 1000.0)));
    }

    internal static void WaitForProjectSave(string directory) {
        if (m_writingProjectSave) {
            throw new InvalidOperationException("存档写入回调不能等待正在写入的世界。");
        }
        if (m_pendingProjectSave is { } pending && string.Equals(directory, pending.Directory, StringComparison.OrdinalIgnoreCase)) {
            pending.Completion.GetAwaiter().GetResult();
        }
    }

    static void WaitForPendingProjectSave() => m_pendingProjectSave?.Completion.GetAwaiter().GetResult();

    static void SaveProjectSnapshot(Project owner, ProjectData data, string directory, bool showErrorDialog) {
        m_writingProjectSave = true;
        try {
            try {
                XElement project = new("Project");
                WorldsManager.MakeQuickWorldBackup(directory);
                ModsManager.HookAction(nameof(ModLoader.ProjectXmlSave), loader => {
                    loader.ProjectXmlSave(project);
                    return false;
                });
                data.Save(project);
                GameRuntimeServices.ForProject(owner)?.LocalPlayerSnapshots?.Restore(project);
                XmlUtils.SetAttributeValue(project, "Version", WorldsManager.ProjectFormatVersion);
                XmlUtils.SetAttributeValue(project, "APIVersion", ModsManager.APIVersionString);
                ModsManager.HookAction(nameof(ModLoader.OnProjectXmlSaved), loader => {
                    loader.OnProjectXmlSaved(project);
                    return false;
                });
                Storage.CreateDirectory(directory);
                WriteProjectXml(Storage.CombinePaths(directory, "Project.xml"), project);
            }
            catch (Exception error) {
                ReportProjectSaveFailure(owner, error, showErrorDialog);
                if (GameRuntimeServices.IsHeadless) {
                    throw;
                }
                return;
            }

            try {
                PlayedTimeTracker.OnProjectXmlSaved(owner);
            }
            catch (Exception error) {
                Log.Warning(error);
            }
        }
        finally {
            m_writingProjectSave = false;
        }
    }

    static void ReportProjectSaveFailure(Project owner, Exception error, bool showErrorDialog) {
        string title = LanguageControl.Get(fName, "2");
        Log.Error($"{title}\n{error}");
        if (showErrorDialog) {
            Dispatcher.TryDispatch(() => {
                if (Project != null && !ReferenceEquals(owner, Project)) {
                    return;
                }
                DialogsManager.ShowDialog(
                    null,
                    new MessageDialog(title, $"{error.Message}\n{LanguageControl.Get(fName, "3")}", LanguageControl.Ok, null, null)
                );
            });
        }
    }

    internal static ProjectData CaptureProjectDataForSave(Project project, TerrainSavePurpose purpose) {
        SubsystemTerrain terrain = project.FindSubsystem<SubsystemTerrain>();
        if (terrain == null) {
            return project.Save();
        }

        TerrainSavePurpose previous = terrain.SavePurpose;
        terrain.SavePurpose = purpose;
        try {
            return project.Save();
        }
        finally {
            terrain.SavePurpose = previous;
        }
    }

    internal static void WriteProjectXml(string projectFileName, XElement project) {
        string pendingFileName = $"{projectFileName}.{Guid.NewGuid():N}.tmp";
        try {
            // 写完并关闭同目录临时文件后，再替换上一份完整存档。
            using (Stream stream = Storage.OpenFile(pendingFileName, OpenFileMode.Create)) {
                XmlUtils.SaveXmlToStream(project, stream, null, true);
            }
            Storage.MoveFile(pendingFileName, projectFileName);
        }
        finally {
            Storage.TryDeleteFile(pendingFileName);
        }
    }

    static void RemoveRemotePlayerEntitiesFromStorageSave(Project project, ProjectData projectData) {
        if (!NetworkManager.IsServerRunning || projectData?.EntityDataList?.EntitiesData == null) {
            return;
        }
        SubsystemPlayers subsystemPlayers = project.FindSubsystem<SubsystemPlayers>(throwOnError: true);
        HashSet<int> localPlayerIndexes = subsystemPlayers.PlayersData
            .Where(playerData => playerData.IsMainPlayer)
            .Select(playerData => playerData.PlayerIndex)
            .ToHashSet();
        projectData.EntityDataList.EntitiesData.RemoveAll(entityData => {
            ValuesDictionary playerComponentValues = entityData.ValuesDictionary.GetValue<ValuesDictionary>("Player", null);
            if (playerComponentValues == null) {
                return false;
            }
            int playerIndex = playerComponentValues.GetValue("PlayerIndex", -1);
            return playerIndex >= 0 && !localPlayerIndexes.Contains(playerIndex);
        });
    }

    sealed record ProjectSave(string Directory, Task Completion);
}
