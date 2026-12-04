using System.Reflection;
using System.Xml.Linq;
using Game.IContentReader;
using StringReader = Game.IContentReader.StringReader;
#if !BROWSER
using Engine;
#endif

namespace Game {
    public class SurvivalCraftModEntity : ModEntity {
        public new const string fName = "SurvivalCraftModEntity";
        private XElement m_builtinCraftingRecipes;

        public SurvivalCraftModEntity() {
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
            MemoryStream memoryStream = new();
            const string ContentPath = "app:/Content.zip";
            if (Storage.FileExists(ContentPath)) //检测外置资源是否存在，如果不存在就使用内置资源
            {
                Storage.OpenFile(ContentPath, OpenFileMode.Read).CopyTo(memoryStream);
            }
            else {
                Assembly.GetExecutingAssembly().GetManifestResourceStream("Game.Content.zip")?.CopyTo(memoryStream);
            }
            if (memoryStream == null) {
                throw new Exception("Unable to load Content.zip file.");
            }
            Size = memoryStream.Length;
            memoryStream.Position = 0L;
            ModArchive = ZipArchive.Open(memoryStream);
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
            m_blockDefinitions = definitions;
            return definitions;
        }

        public override void LoadBlocksData() {
            LoadingScreen.Info($"[{modInfo?.Name}] {LanguageControl.Get(fName, "1")}");
            const string extension = ".yml";
            YamlCraftingRecipes craftingRecipes = new();
            YamlBlockDrops drops = new();
            YamlEggTypes eggTypes = new();
            YamlResourceDisplay display = new(
                ContentManager.Get<string>("Blocks/000-Display", extension),
                "Assets/Blocks/000-Display.yml"
            );
            ContentManager.Dispose("Blocks/000-Display.yml");
            foreach (string category in display.Categories) {
                BlocksManager.AddCategory(category);
            }
            BlocksManager.LoadYamlBlocksData(m_blockDefinitions ?? PrepareBlockDefinitions(), craftingRecipes, drops, eggTypes, display);
            drops.Apply();
            eggTypes.Apply();
            m_builtinCraftingRecipes = craftingRecipes.CreateXml();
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

        public override void LoadXdb(ref XElement xElement) {
            LoadingScreen.Info($"[{modInfo?.Name}] {LanguageControl.Get(fName, "2")}");
            XElement database = new(ContentManager.Get<XElement>("Database"));
            ContentManager.Dispose("Database");
            LoadDatabaseDefaults(database, "Subsystems", "SubsystemTemplate");
            LoadDatabaseDefaults(database, "Components", "ComponentTemplate");
            const string templatesPath = "Assets/Entities/000-Templates.yml";
            if (ModFiles.ContainsKey(templatesPath)) {
                YamlEntityTemplates.Apply(
                    database,
                    ContentManager.Get<string>("Entities/000-Templates", ".yml"),
                    templatesPath
                );
                ContentManager.Dispose("Entities/000-Templates.yml");
            }
            xElement = database;
            const string extension = ".yml";
            const string entitiesPrefix = "Assets/Entities/";
            string[] entityFiles = ModFiles.Keys
                .Where(path => path.StartsWith(entitiesPrefix, StringComparison.Ordinal)
                    && path.EndsWith(extension, StringComparison.Ordinal)
                    && !path.EndsWith("000-Display.yml", StringComparison.Ordinal)
                    && !path.EndsWith("000-Templates.yml", StringComparison.Ordinal))
                .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                .ToArray();
            EntityResourceManager.BeginLoad("Assets/Entities");
            EntityResourceManager.LoadDisplay(
                ContentManager.Get<string>("Entities/000-Display", extension),
                "Assets/Entities/000-Display.yml"
            );
            ContentManager.Dispose("Entities/000-Display.yml");
            foreach (string path in entityFiles) {
                string assetName = path[entitiesPrefix.Length..^extension.Length];
                EntityResourceManager.LoadFile(ContentManager.Get<string>("Entities/" + assetName, extension), path);
                ContentManager.Dispose("Entities/" + assetName + extension);
            }
            EntityResourceManager.FinishLoad();
        }

        private void LoadDatabaseDefaults(XElement database, string directory, string templateName) {
            const string assetsPrefix = "Assets/";
            const string extension = ".yml";
            string prefix = assetsPrefix + directory + "/";
            YamlDatabaseDefaults.Apply(
                database,
                directory,
                templateName,
                ModFiles.Keys.Where(path => path.StartsWith(prefix, StringComparison.Ordinal)
                    && path.EndsWith(extension, StringComparison.Ordinal) && !path.AsSpan(prefix.Length).Contains('/'))
                    .Order(StringComparer.Ordinal)
                    .Select(path => (path, ContentManager.Get<string>(path[assetsPrefix.Length..^extension.Length], extension)))
            );
        }

        public override void LoadCr(ref XElement xElement) {
            LoadingScreen.Info($"[{modInfo?.Name}] {LanguageControl.Get(fName, "3")}");
            if (m_builtinCraftingRecipes == null) {
                throw new InvalidOperationException("Load built-in block definitions before loading crafting recipes.");
            }
            xElement = new XElement(m_builtinCraftingRecipes);
        }

        public override void LoadClo(ClothingBlock block, ref XElement xElement) {
            LoadingScreen.Info($"[{modInfo?.Name}] {LanguageControl.Get(fName, "4")}");
            const string prefix = "Assets/Clothes/";
            const string extension = ".yml";
            Dictionary<string, string> files = new(StringComparer.Ordinal);
            foreach (string path in ModFiles.Keys.Where(path => path.StartsWith(prefix, StringComparison.Ordinal)
                && path.EndsWith(extension, StringComparison.Ordinal) && !path.AsSpan(prefix.Length).Contains('/'))) {
                string name = path[prefix.Length..];
                files.Add(name, ContentManager.Get<string>("Clothes/" + name[..^extension.Length], extension));
            }
            bool hasXmlOverride = ContentManager.ContainsKey("Clothes.xml");
            XElement builtIn = null;
            if (files.Count > 0 || !hasXmlOverride) {
                builtIn = YamlClothingData.Load(files, out Dictionary<string, int> resourceIndices);
                if (block != null) {
                    block.ResourceIndices = resourceIndices;
                }
            }
            if (hasXmlOverride) {
                xElement = new XElement(ContentManager.Get<XElement>("Clothes"));
                ContentManager.Dispose("Clothes");
                return;
            }
            xElement = builtIn;
        }

        public override void SaveSettings(XElement xElement) { }
        public override void LoadSettings(XElement xElement) { }
    }
}
