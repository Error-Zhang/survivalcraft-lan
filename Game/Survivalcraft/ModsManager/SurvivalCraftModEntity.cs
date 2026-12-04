using System.Reflection;
using System.Xml.Linq;
using Game.IContentReader;
using YamlDotNet.RepresentationModel;
using StringReader = Game.IContentReader.StringReader;
#if !BROWSER
using Engine;
#endif

namespace Game {
    public class SurvivalCraftModEntity : ModEntity {
        public new const string fName = "SurvivalCraftModEntity";
        private YamlCraftingRecipes m_builtinCraftingRecipes;

        public SurvivalCraftModEntity() : this(null) { }

        internal SurvivalCraftModEntity(Stream content) {
            List<IContentReader.IContentReader> readers = new();
            readers.AddRange(
                [
                    new AssemblyReader(),
                    new BitmapFontReader(),
                    new DaeModelReader(),
                    new ImageReader(),
                    new JsonArrayReader(),
                    new JsonObjectReader(),
                    new JsonDocumentReader(),
                    new IContentReader.JsonModelReader(),
                    new MtllibStructReader(),
                    new IContentReader.ObjModelReader(),
                    new ShaderReader(),
                    new SoundBufferReader(),
                    new StreamingSourceReader(),
                    new StringReader(),
                    new SubtextureReader(),
                    new Texture2DReader(),
                    new VectorFontReader(),
                    new XmlReader(),
                    new ContentStreamReader()
                ]
            );
            for (int i = 0; i < readers.Count; i++) {
                ContentManager.ReaderList.Add(readers[i].Type, readers[i]);
            }
#if BROWSER
            Engine.Browser.BrowserInterop.SetContentPtr(ContentFileBridge.Initialize());
            while (!ContentFileBridge.GetIsDownloaded()) {
                Thread.Sleep(100);
            }
            UnmanagedMemoryStream memoryStream = ContentFileBridge.GetStream();
            Size = memoryStream.Length;
            ModArchive = ZipArchive.Open(memoryStream);
#else
            if (content == null) {
                const string contentPath = "app:/Content.zip";
                using Stream source = Storage.FileExists(contentPath)
                    ? Storage.OpenFile(contentPath, OpenFileMode.Read)
                    : Assembly.GetExecutingAssembly().GetManifestResourceStream("Game.Content.zip")
                        ?? throw new FileNotFoundException("Unable to load Content.zip.");
                MemoryStream buffer = new();
                source.CopyTo(buffer);
                buffer.Position = 0;
                content = buffer;
            }
            Size = content.Length;
            ModArchive = ZipArchive.Open(content);
#endif
            InitResources();
            if (modInfo != null) {
                modInfo.LoadOrder = (int)LoadOrder.Survivalcraft;
            }
        }

        private List<BlocksManager.YamlBlockDefinition> m_blockDefinitions;

        internal IReadOnlyList<BlocksManager.YamlBlockDefinition> PrepareBlockDefinitions() {
            const string assetsPrefix = "Assets/";
            const string blockDirectory = assetsPrefix + "Blocks/";
            const string extension = ".yml";
            string[] blockFiles = ModFiles.Keys
                .Where(path => path.StartsWith(blockDirectory, StringComparison.Ordinal) && path.EndsWith(extension, StringComparison.Ordinal))
                .Where(path => !path.EndsWith("000-Display.yml", StringComparison.Ordinal))
                .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                .ToArray();
            if (blockFiles.Length == 0) {
                throw new InvalidDataException($"No built-in block definitions were found in '{blockDirectory}'.");
            }

            List<BlocksManager.YamlBlockDefinition> definitions = [];
            foreach (string path in blockFiles) {
                string assetName = path[assetsPrefix.Length..^extension.Length];
                string fileName = Path.GetFileName(assetName);
                if (fileName.Length <= 4 || fileName[3] != '-'
                    || !char.IsAsciiDigit(fileName[0]) || !char.IsAsciiDigit(fileName[1]) || !char.IsAsciiDigit(fileName[2])) {
                    throw new InvalidDataException($"Expected a block file name in the format 000-Category.yml, found '{path}'.");
                }

                try {
                    definitions.AddRange(BlocksManager.ReadYamlBlockDefinitions(ContentManager.Get<string>(assetName, extension), path));
                }
                catch (Exception exception) {
                    throw new InvalidDataException($"Failed to load built-in block definitions from '{path}'.", exception);
                }
            }
            HashSet<string> ids = new(StringComparer.Ordinal);
            YamlScalarNode className = new("ClassName");
            foreach (BlocksManager.YamlBlockDefinition definition in definitions) {
                if (!ids.Add(definition.Id)) {
                    throw new InvalidDataException($"{definition.Source}: duplicate block ID '{definition.Id}'.");
                }
                if (!ResourceBindings.Blocks.ContainsKey(definition.Id)) {
                    throw new InvalidDataException($"{definition.Source}: no BlockId attribute declares '{definition.Id}'.");
                }
                if (definition.Properties.Children.ContainsKey(className)) {
                    throw new InvalidDataException($"{definition.Source}/{definition.Id}: bind the block ID with BlockIdAttribute.");
                }
            }
            foreach (string id in ResourceBindings.Blocks.Keys) {
                if (!ids.Contains(id)) {
                    throw new InvalidDataException($"Block binding '{id}' has no YAML definition.");
                }
            }
            m_blockDefinitions = definitions;
            return definitions;
        }

        internal void LoadBlocksData() {
            LoadingScreen.Info($"[{modInfo?.Name}] {LanguageControl.Get(fName, "1")}");
            const string extension = ".yml";
            YamlCraftingRecipes craftingRecipes = new();
            YamlBlockDrops drops = new();
            YamlEggTypes eggTypes = new();
            YamlResourceDisplay display = new(
                ContentManager.Get<string>("Blocks/000-Display", extension),
                "Assets/Blocks/000-Display.yml"
            );
            display.ValidateReferences(ResourceBindings.Blocks.ContainsKey);
            ContentManager.Dispose("Blocks/000-Display.yml");
            foreach (string category in display.Categories) {
                BlocksManager.AddCategory(category);
            }
            BlocksManager.LoadYamlBlocksData(m_blockDefinitions ?? PrepareBlockDefinitions(), craftingRecipes, drops, eggTypes, display);
            drops.Apply();
            eggTypes.Apply();
            m_builtinCraftingRecipes = craftingRecipes;
        }

        public override Assembly[] GetAssemblies() => [typeof(BlocksManager).Assembly];

        public override void HandleAssembly(Assembly assembly) {
#pragma warning disable IL2026
            Type[] types = assembly.GetTypes();
#pragma warning restore IL2026
            foreach (Type type in types) {
                if (type.IsSubclassOf(typeof(ModLoader))
                    && !type.IsAbstract) {
#pragma warning disable IL2072
                    if (Activator.CreateInstance(type) is not ModLoader modLoader) {
#pragma warning restore IL2072
                        continue;
                    }
                    modLoader.Entity = this;
                    modLoader.__ModInitialize();
                    Loaders.Add(modLoader);
                    if (modLoader is SurvivalCraftModLoader) {
                        Loader = modLoader;
                    }
                    ModsManager.ModLoaders.Add(modLoader);
                }
                else if (type.IsSubclassOf(typeof(Block))
                    && !type.IsAbstract) {
#pragma warning disable IL2072
                    FieldInfo fieldInfo = type.GetRuntimeFields().FirstOrDefault(p => p.Name == "Index" && p.IsPublic && p.IsStatic);
#pragma warning restore IL2072
                    if (fieldInfo == null
                        || fieldInfo.FieldType != typeof(int)) {
                        ModsManager.AddException(
                            new InvalidOperationException($"Block type \"{type.FullName}\" does not have static field Index of type int.")
                        );
                    }
                    else {
                        BlockTypes.Add(type);
                    }
                }
                else if (type.IsSubclassOf(typeof(SubsystemCreatureSpawn.CreatureType))
                    && !type.IsAbstract) {
                    SubsystemCreatureSpawn.m_creatureSpawnRules.TryAdd(type.FullName, type);
                }
            }
        }

        internal TemplatesDatabase.Database LoadDatabase() {
            LoadingScreen.Info($"[{modInfo?.Name}] {LanguageControl.Get(fName, "2")}");
            const string extension = ".yml";
            YamlGameDatabase database = new();
            LoadDatabaseFiles(database, "Components", "Components");
            LoadDatabaseFiles(database, "Subsystems", "Subsystems");
            const string projects = "Worlds/030-Projects";
            database.AddFile("Assets/" + projects + extension, ContentManager.Get<string>(projects, extension), "Projects");
            ContentManager.Dispose(projects + extension);
            EntityResourceManager.BeginLoad();
            EntityResourceManager.LoadDisplay(
                ContentManager.Get<string>("Entities/000-Display", extension),
                "Assets/Entities/000-Display.yml"
            );
            ContentManager.Dispose("Entities/000-Display.yml");
            LoadDatabaseFiles(database, "Entities", "Creatures");
            EntityResourceManager.FinishLoad();
            return database.Build();
        }

        private void LoadDatabaseFiles(YamlGameDatabase database, string directory, string section) {
            const string assetsPrefix = "Assets/";
            const string extension = ".yml";
            string prefix = assetsPrefix + directory + "/";
            string[] paths = ModFiles.Keys.Where(path => path.StartsWith(prefix, StringComparison.Ordinal)
                && path.EndsWith(extension, StringComparison.Ordinal)
                && !path.AsSpan(prefix.Length).Contains('/')
                && path != "Assets/Entities/000-Display.yml")
                .Order(StringComparer.Ordinal).ToArray();
            if (paths.Length == 0) {
                throw new InvalidDataException($"No database resources found in '{prefix}'.");
            }
            foreach (string path in paths) {
                string asset = path[assetsPrefix.Length..^extension.Length];
                var entries = database.AddFile(path, ContentManager.Get<string>(asset, extension), section);
                ContentManager.Dispose(asset + extension);
                if (section == "Creatures") {
                    EntityResourceManager.LoadEntries(entries, path);
                }
            }
        }

        internal IEnumerable<CraftingRecipe> LoadCraftingRecipes() {
            LoadingScreen.Info($"[{modInfo?.Name}] {LanguageControl.Get(fName, "3")}");
            if (m_builtinCraftingRecipes == null) {
                throw new InvalidOperationException("Load built-in block definitions before loading crafting recipes.");
            }
            return m_builtinCraftingRecipes.CreateRecipes();
        }

        internal XElement LoadClothing(ClothingBlock block) {
            LoadingScreen.Info($"[{modInfo?.Name}] {LanguageControl.Get(fName, "4")}");
            const string prefix = "Assets/Clothes/";
            const string extension = ".yml";
            Dictionary<string, string> files = new(StringComparer.Ordinal);
            foreach (string path in ModFiles.Keys.Where(path => path.StartsWith(prefix, StringComparison.Ordinal)
                && path.EndsWith(extension, StringComparison.Ordinal) && !path.AsSpan(prefix.Length).Contains('/'))) {
                string name = path[prefix.Length..];
                files.Add(name, ContentManager.Get<string>("Clothes/" + name[..^extension.Length], extension));
            }
            XElement clothing = YamlClothingData.Load(files, out Dictionary<string, int> resourceIndices);
            block.ResourceIndices = resourceIndices;
            return clothing;
        }

        public override void SaveSettings(XElement xElement) { }
        public override void LoadSettings(XElement xElement) { }
    }
}
