using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Engine;
using Engine.Platform;

using TemplatesDatabase;

namespace Game {
    public class PlayScreen : Screen {
        public ListPanelWidget m_worldsListWidget;
        public ButtonWidget m_playButton;
        public ButtonWidget m_newWorldButton;
        public ButtonWidget m_propertiesButton;

        public static int MaxWorlds = 300;
        public double m_modTipsTime;
        public long m_totalWorldsSize;
        public CultureInfo m_cultureInfo;
        public static string fName = "PlayScreen";

        sealed record WorldListRefresh(BusyDialog Dialog, string SelectedDirectory, string RequestedWorld) {
            public CancellationTokenSource Cancellation { get; } = new();
        }

        WorldListRefresh m_worldListRefresh;

        public virtual void OnWorldsListWidgetItemClicked(object item) {
            if (item != null
                && m_worldsListWidget.SelectedItem == item) {
                Play(item);
            }
        }

        public Widget WorldInfoWidget(object item) {
            WorldInfo worldInfo = (WorldInfo)item;
            XElement node2 = ContentManager.Get<XElement>("Widgets/SavedWorldItem");
            ContainerWidget containerWidget = (ContainerWidget)LoadWidget(this, node2, null);
            LabelWidget labelWidget = containerWidget.Children.Find<LabelWidget>("WorldItem.Name");
            LabelWidget labelWidget2 = containerWidget.Children.Find<LabelWidget>("WorldItem.Details");
            containerWidget.Tag = worldInfo;
            labelWidget.Text = worldInfo.WorldSettings.Identity.Name;
            labelWidget2.Text = string.Format(
                "{0} | {1} | {2} | {3} | {4}",
                DataSizeFormatter.Format(worldInfo.Size),
                worldInfo.LastSaveTime.ToLocalTime().ToString(m_cultureInfo),
                worldInfo.PlayerInfos.Count > 1
                    ? string.Format(LanguageControl.GetContentWidgets(fName, 9), worldInfo.PlayerInfos.Count)
                    : string.Format(LanguageControl.GetContentWidgets(fName, 10), 1),
                LanguageControl.Get("GameMode", worldInfo.WorldSettings.Rules.GameMode.ToString()),
                LanguageControl.Get("EnvironmentBehaviorMode", worldInfo.WorldSettings.EnvironmentRules.EnvironmentBehaviorMode.ToString())
            );
            if (worldInfo.SerializationVersion != WorldsManager.ProjectFormatVersion) {
                labelWidget2.Text = $"{labelWidget2.Text} | {(string.IsNullOrEmpty(worldInfo.SerializationVersion)
                    ? LanguageControl.GetContentWidgets("Usual", "Unknown")
                    : $"({worldInfo.SerializationVersion})")}";
            }
            ModsManager.HookAction(
                "LoadWorldInfoWidget",
                loader => {
                    loader.LoadWorldInfoWidget(worldInfo, node2, ref containerWidget);
                    return false;
                }
            );
            return containerWidget;
        }

        public PlayScreen() {
            XElement node = ContentManager.Get<XElement>("Screens/PlayScreen");
            LoadContents(this, node);
            m_worldsListWidget = Children.Find<ListPanelWidget>("WorldsList");
            m_playButton = Children.Find<ButtonWidget>("Play");
            m_newWorldButton = Children.Find<ButtonWidget>("NewWorld");
            m_propertiesButton = Children.Find<ButtonWidget>("Properties");
            ListPanelWidget worldsListWidget = m_worldsListWidget;
            worldsListWidget.ItemWidgetFactory = (Func<object, Widget>)Delegate.Combine(worldsListWidget.ItemWidgetFactory, WorldInfoWidget);
            m_worldsListWidget.ScrollPosition = 0f;
            m_worldsListWidget.ScrollSpeed = 0f;
            m_worldsListWidget.ItemClicked += OnWorldsListWidgetItemClicked;
            m_modTipsTime = -10000000f;
            m_cultureInfo = PlatformInfo.Current == PlatformKind.Browser || Program.SystemLanguage == null
                ? CultureInfo.CurrentCulture
                : new CultureInfo(Program.SystemLanguage);
        }

        public override void Enter(object[] parameters) {
            CancelWorldListRefresh();
            string selectedDirectory = (m_worldsListWidget.SelectedItem as WorldInfo)?.DirectoryName;
            string requestedWorld = parameters is { Length: > 0 } ? parameters[0] as string : null;
            WorldListRefresh request = new(new BusyDialog(LanguageControl.GetContentWidgets(fName, 5), null), selectedDirectory, requestedWorld);
            m_worldListRefresh = request;
            CancellationToken cancellation = request.Cancellation.Token;
            DialogsManager.ShowDialog(this, request.Dialog);
            _ = Task.Run(() => RefreshWorldList(request, cancellation));
        }

        public override void Leave() => CancelWorldListRefresh();

        public override void Dispose() {
            CancelWorldListRefresh();
            base.Dispose();
        }

        void RefreshWorldList(WorldListRefresh request, CancellationToken cancellation) {
            try {
                WorldInfo[] worlds = WorldsManager.ReadWorldInfos(cancellation);
                cancellation.ThrowIfCancellationRequested();
                Dispatcher.TryDispatch(() => CompleteWorldListRefresh(request, worlds, null));
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            catch (Exception error) {
                Log.Error(error);
                Dispatcher.TryDispatch(() => CompleteWorldListRefresh(request, null, error));
            }
        }

        void CompleteWorldListRefresh(WorldListRefresh request, WorldInfo[] worlds, Exception error) {
            if (!ReferenceEquals(m_worldListRefresh, request) || !ReferenceEquals(ScreensManager.CurrentScreen, this)) {
                return;
            }
            m_worldListRefresh = null;
            request.Cancellation.Dispose();
            if (error != null) {
                DialogsManager.HideDialog(request.Dialog);
                if (ReferenceEquals(ScreensManager.CurrentScreen, this) && m_worldListRefresh == null) {
                    DialogsManager.Alert(LanguageControl.Error, error.Message, this);
                }
                return;
            }

            WorldsManager.PublishWorldInfos(worlds);
            m_worldsListWidget.ClearItems();
            m_worldsListWidget.AddItems(worlds.OrderByDescending(world => world.LastSaveTime));
            m_totalWorldsSize = worlds.Sum(world => world.Size);
            if (request.SelectedDirectory != null) {
                m_worldsListWidget.SelectedItem = Array.Find(worlds, world => world.DirectoryName == request.SelectedDirectory);
            }
            DialogsManager.HideDialog(request.Dialog);
            if (request.RequestedWorld == null || !ReferenceEquals(ScreensManager.CurrentScreen, this) || m_worldListRefresh != null) {
                return;
            }
            WorldInfo requested = Array.Find(worlds, world => Storage.GetFileName(world.DirectoryName) == request.RequestedWorld);
            if (requested != null) {
                Play(requested);
            }
            else {
                DialogsManager.Alert(LanguageControl.Error, string.Format(LanguageControl.Get(fName, "12"), request.RequestedWorld), this);
            }
        }

        void CancelWorldListRefresh() {
            if (m_worldListRefresh is not { } request) {
                return;
            }
            m_worldListRefresh = null;
            request.Cancellation.Cancel();
            request.Cancellation.Dispose();
            DialogsManager.HideDialog(request.Dialog);
        }

        static bool ContainsWorld(string directoryName) {
            foreach (WorldInfo world in WorldsManager.WorldInfos) {
                if (world.DirectoryName == directoryName) {
                    return true;
                }
            }
            return false;
        }

        public override void Update() {
            Vector2 size = SettingsManager.UIScale > 1f ? new Vector2(250, 60) : new Vector2(310, 60);
            m_playButton.Size = size;
            m_newWorldButton.Size = size;
            if (m_worldsListWidget.SelectedItem is WorldInfo selected
                && !ContainsWorld(selected.DirectoryName)) {
                m_worldsListWidget.SelectedItem = null;
            }
            if (m_worldsListWidget.Items.Count > 0) {
                Children.Find<LabelWidget>("TopBar.Label").Text = string.Format(
                    LanguageControl.Get(fName, m_worldsListWidget.Items.Count > 1 ? "10" : "9"),
                    m_worldsListWidget.Items.Count,
                    DataSizeFormatter.Format(m_totalWorldsSize, 2)
                );
            }
            else {
                Children.Find<LabelWidget>("TopBar.Label").Text = LanguageControl.Get(fName, "11");
            }
            m_playButton.IsEnabled = m_worldsListWidget.SelectedItem != null;
            m_propertiesButton.IsEnabled = m_worldsListWidget.SelectedItem != null;
            if (m_playButton.IsClicked
                && m_worldsListWidget.SelectedItem != null) {
                Play(m_worldsListWidget.SelectedItem);
            }
            if (m_newWorldButton.IsClicked) {
                if (WorldsManager.WorldInfos.Count >= MaxWorlds) {
                    DialogsManager.ShowDialog(
                        null,
                        new MessageDialog(
                            LanguageControl.GetContentWidgets(fName, 7),
                            string.Format(LanguageControl.GetContentWidgets(fName, 8), MaxWorlds),
                            LanguageControl.GetContentWidgets("Usual", "ok"),
                            null,
                            null
                        )
                    );
                }
                else {
                    ScreensManager.SwitchScreen("NewWorld");
                    m_worldsListWidget.SelectedItem = null;
                }
            }
            if (m_propertiesButton.IsClicked
                && m_worldsListWidget.SelectedItem != null) {
                WorldInfo worldInfo = (WorldInfo)m_worldsListWidget.SelectedItem;
                ScreensManager.SwitchScreen("ModifyWorld", worldInfo.DirectoryName, worldInfo.WorldSettings);
            }
            if (Input.Back
                || Input.Cancel
                || Children.Find<ButtonWidget>("TopBar.Back").IsClicked) {
                ScreensManager.SwitchScreen("MainMenu");
                m_worldsListWidget.SelectedItem = null;
            }
        }

        /// <summary>
        /// </summary>
        /// <param name="item">实际类型为WorldInfo</param>
        public void Play(object item) {
            bool flag = false;
            WorldInfo worldInfo = item as WorldInfo;
            string languageType = !ModsManager.Configs.TryGetValue("Language", out string config) ? "zh-CN" : config;
            if (languageType == "zh-CN"
                && Time.RealTime - m_modTipsTime > 3600f) {
                m_modTipsTime = Time.RealTime;
                flag |= ShowTips(item);
            }
            List<ValuesDictionary> modsNotLoaded = [];
            List<ValuesDictionary> modsVersionNotCapable = [];
            if (worldInfo != null) {
                XElement projectNode = WorldsManager.GetProjectNode(worldInfo);
                if (projectNode != null) {
                    XElement subsystemUsedModsNode = WorldsManager.GetSubsystemNode(projectNode, "UsedMods", false);
                    if (subsystemUsedModsNode != null) {
                        ValuesDictionary subsystemValuesDictionary = new();
                        subsystemValuesDictionary.ApplyOverrides(subsystemUsedModsNode);
                        int modsCount = subsystemValuesDictionary.GetValue("ModsCount", 0);
                        ValuesDictionary valuesDictionary = subsystemValuesDictionary.GetValue<ValuesDictionary>("Mods", null);
                        if (valuesDictionary != null) {
                            for (int i = 0; i < modsCount; i++) {
                                ValuesDictionary modDictionary = valuesDictionary.GetValue<ValuesDictionary>(i.ToString(), null);
                                if (modDictionary == null) {
                                    continue;
                                }
                                string packageName = modDictionary.GetValue("PackageName", string.Empty);
                                if (ModsManager.IsIntegratedMultiplayerPackage(packageName)) {
                                    continue;
                                }
                                bool entityGotten = ModsManager.GetModEntity(packageName, out ModEntity modEntity);
                                if (!entityGotten) {
                                    modsNotLoaded.Add(modDictionary);
                                    continue;
                                }
                                bool versionComparePass = modEntity?.Loader?.CompareModVersion(
                                        modEntity.modInfo.Version,
                                        modDictionary.GetValue("Version", "?")
                                    )
                                    ?? true;
                                modDictionary.SetValue("CurrentVersion", modEntity.modInfo.Version);
                                if (!versionComparePass) {
                                    modsVersionNotCapable.Add(modDictionary);
                                }
                            }
                        }
                    }
                }
            }
            if (!flag) {
                if (modsNotLoaded.Count > 0
                    || modsVersionNotCapable.Count > 0) {
                    StringBuilder text = new();
                    if (modsNotLoaded.Count > 0) {
                        text.AppendLine(LanguageControl.Get(fName, 3));
                    }
                    foreach (ValuesDictionary modDictionary in modsNotLoaded) {
                        text.AppendLine(
                            string.Format(
                                LanguageControl.Get(fName, 4),
                                modDictionary.GetValue("Name", "?"),
                                modDictionary.GetValue("Version", "?")
                            )
                        );
                    }
                    if (modsVersionNotCapable.Count > 0) {
                        text.AppendLine(LanguageControl.Get(fName, 5));
                    }
                    foreach (ValuesDictionary modDictionary in modsVersionNotCapable) {
                        text.AppendLine(
                            string.Format(
                                LanguageControl.Get(fName, 6),
                                modDictionary.GetValue("Name", "?"),
                                modDictionary.GetValue("Version", "?"),
                                modDictionary.GetValue("CurrentVersion", "?")
                            )
                        );
                    }
                    text.AppendLine(LanguageControl.Get(fName, 7));
                    DialogsManager.ShowDialog(
                        this,
                        new MessageDialog(
                            LanguageControl.Get(fName, 8),
                            text.ToString(),
                            LanguageControl.Yes,
                            LanguageControl.No,
                            delegate (MessageDialogButton button) {
                                if (button == MessageDialogButton.Button1) {
                                    GameLoad(item);
                                }
                            }
                        )
                    );
                }
                else {
                    GameLoad(item);
                }
            }
        }

        public void GameLoad(object item) {
            ModsManager.HookAction(
                "BeforeGameLoading",
                loader => {
                    item = loader.BeforeGameLoading(this, item);
                    return false;
                }
            );
            ScreensManager.SwitchScreen("GameLoading", item, null);
            m_worldsListWidget.SelectedItem = null;
        }

        public bool ShowTips(object item) {
            string tips = string.Empty;
            int num = 1;
            try {
                foreach (ModEntity modEntity in ModsManager.ModList) {
                    foreach (MotdManager.FilterMod value in MotdManager.FilterModAll) {
                        if (value.FilterAPIVersion == ModsManager.APIVersionString
                            && value.PackageName == modEntity.modInfo.PackageName
                            && CompareVersion(value.Version, modEntity.modInfo.Version)) {
                            tips += $"{num}.{modEntity.modInfo.Name}(v{modEntity.modInfo.Version})  {value.Explanation}\n";
                            num++;
                        }
                    }
                }
            }
            catch {
                return false;
            }
            if (!string.IsNullOrEmpty(tips)) {
                DialogsManager.ShowDialog(
                    null,
                    new MessageDialog(
                        LanguageControl.Get(fName, "1"),
                        tips,
                        LanguageControl.Get(fName, "2"),
                        LanguageControl.Back,
                        delegate (MessageDialogButton button) {
                            if (button == MessageDialogButton.Button1) {
                                GameLoad(item);
                            }
                        }
                    )
                );
                return true;
            }
            return false;
        }

        public bool CompareVersion(string v1, string v2) {
            if (v1 == "all") {
                return true;
            }
            if (v1.Contains("~")) {
                string[] versions = v1.Split(['~'], StringSplitOptions.RemoveEmptyEntries);
                try {
                    double minv = double.Parse(versions[0]);
                    double maxv = double.Parse(versions[1]);
                    double v = double.Parse(v2);
                    return v >= minv && v <= maxv;
                }
                catch {
                    return false;
                }
            }
            if (v1.Contains(";")) {
                string[] versions = v1.Split([';'], StringSplitOptions.RemoveEmptyEntries);
                foreach (string v in versions) {
                    if (v == v2) {
                        return true;
                    }
                }
                return false;
            }
            return v1 == v2;
        }
    }
}


