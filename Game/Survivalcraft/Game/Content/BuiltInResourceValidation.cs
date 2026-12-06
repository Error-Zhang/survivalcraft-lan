#if WINDOWS
using System.IO.Compression;
using System.Reflection;
using Engine;
using Engine.Media;
using Game.Animation;
using Game.IContentReader;
using TemplatesDatabase;

namespace Game {
    internal static class BuiltInResourceValidation {
        public static void Validate(string packagePath, IEnumerable<string> modPaths) {
            Dispatcher.Initialize();
            ContentManager.Initialize();
            ModsManager.EnsureAssemblyResolver();
            using FileStream package = File.OpenRead(packagePath);
            SurvivalCraftModEntity builtIn = new(package);
            using ZipArchive builtInArchive = builtIn.ModArchive;
            if (builtIn.IsDisabled) {
                throw new InvalidDataException($"{packagePath}: invalid built-in resource package metadata.");
            }
            ModsManager.SurvivalCraftModEntity = builtIn;
            ModsManager.ModList.Add(builtIn);
            builtIn.CombineContent();
            List<ZipArchive> archives = [];
            try {
                LoadModResources(modPaths, archives);
                ValidateLoadedResources(builtIn, packagePath);
            }
            finally {
                foreach (ZipArchive archive in archives) {
                    archive.Dispose();
                }
            }
        }

        static void ValidateLoadedResources(SurvivalCraftModEntity builtIn, string packagePath) {
            using (Stream language = ContentManager.GetStream("Lang/en-US.json")
                ?? throw new InvalidDataException($"{packagePath}: missing Lang/en-US.json.")) {
                LanguageControl.loadJson(language);
            }
            if (LanguageControl.jsonNode == null) {
                throw new InvalidDataException($"{packagePath}: invalid Lang/en-US.json.");
            }

            DatabaseManager.Load(builtIn.LoadDatabase());
            AnimationDriverRegistration.Register();
            AnimationResources.Load();
            ValidateEntityAnimations();

            using Stream atlasLayout = ContentManager.GetStream(BlocksTexturesManager.DefaultAtlasAsset + ".json")
                ?? throw new InvalidDataException($"{packagePath}: missing generated block atlas layout.");
            BlockTextureAtlas.Load(atlasLayout);
            BlockRegistry.InitializeBlocks(null, ValidateBlockModels);
            EntityResourceManager.ValidateBlockReferences();

            ClothingSlot.Initialize();
            builtIn.LoadClothing(BlockRegistry.Current.GetBlock<ClothingBlock>(throwIfNotFound: true));
            PlayerStartLoadouts.Load(GameRuntimeServices.Application);
            NewWorldDefaults.Create();
            YamlCreatureSpawnRules.Load(null);
        }

        static void LoadModResources(IEnumerable<string> paths, List<ZipArchive> archives) {
            HashSet<string> packages = new(StringComparer.Ordinal) { ModsManager.SurvivalCraftModEntity.modInfo.PackageName };
            List<(ModEntity Mod, Assembly[] Assemblies)> mods = [];
            foreach (string path in paths) {
                ZipArchive archive = ZipFile.OpenRead(path);
                archives.Add(archive);
                ModEntity mod = new(archive);
                if (mod.IsDisabled || !packages.Add(mod.modInfo.PackageName)) {
                    throw new InvalidDataException($"{path}: invalid or duplicate mod package.");
                }
                Assembly[] assemblies = mod.GetAssemblies();
                foreach (Assembly assembly in assemblies) {
                    ModsManager.RegisterModAssembly(assembly);
                }
                mods.Add((mod, assemblies));
            }

            foreach ((ModEntity mod, Assembly[] assemblies) in mods) {
                foreach (Assembly assembly in assemblies) {
                    mod.HandleAssembly(assembly);
                }
                mod.CombineContent();
                mod.BlockDefinitions = ModBlockDefinitions.Read(mod);
                ModsManager.ModList.Add(mod);
            }
        }

        static void ValidateBlockModels(IEnumerable<BlockRegistration> entries) {
            Dictionary<string, ModelData> models = new(StringComparer.Ordinal);
            string[] suffixes = new DaeModelReader().DefaultSuffix;
            foreach (BlockRegistration entry in entries) {
                if (entry.Block is not IBlockModelProvider provider) {
                    continue;
                }
                string location = entry.Definition?.Location ?? entry.ResourceId;
                var (model, meshes) = provider.BlockModel;
                if (!models.TryGetValue(model, out ModelData data)) {
                    ContentInfo content = suffixes.Select(suffix => ContentManager.Resources.GetValueOrDefault($"{model}.{suffix}"))
                        .FirstOrDefault(resource => resource != null);
                    if (content == null) {
                        throw new InvalidDataException($"{location}: missing block model '{model}'.");
                    }
                    try {
                        data = DaeModelReader.ReadModelData(content);
                    }
                    catch (Exception exception) {
                        throw new InvalidDataException($"{location}: could not read block model '{model}'.", exception);
                    }
                    models.Add(model, data);
                }
                if (meshes.Length == 0 && (data.Meshes.Count == 0 || data.Meshes[0].MeshParts.Count == 0)) {
                    throw new InvalidDataException($"{location}: block model '{model}' requires a first mesh with geometry.");
                }
                foreach (string mesh in meshes) {
                    if (!data.Meshes.Any(part => part.Name == mesh && part.MeshParts.Count > 0)) {
                        throw new InvalidDataException($"{location}: block model '{model}' is missing required mesh '{mesh}' with geometry.");
                    }
                }
            }
        }

        static void ValidateEntityAnimations() {
            foreach (var entity in DatabaseManager.EntitiesValuesDictionaries) {
                foreach (ValuesDictionary component in entity.Values.OfType<ValuesDictionary>()) {
                    string animation = component.GetValue("AnimationConfigName", string.Empty);
                    if (animation.Length > 0 && !AnimationResources.Contains(animation)) {
                        throw new InvalidDataException(
                            $"Assets/Entities/{entity.DatabaseObject.Name}/Components/{component.DatabaseObject.Name}/AnimationConfigName: unknown animation '{animation}'.");
                    }
                }
            }
        }
    }
}
#endif
