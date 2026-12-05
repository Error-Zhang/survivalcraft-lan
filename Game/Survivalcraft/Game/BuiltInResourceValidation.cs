#if WINDOWS
using Engine;
using Engine.Media;
using Game.Animation;
using Game.IContentReader;
using TemplatesDatabase;

namespace Game {
    internal static class BuiltInResourceValidation {
        public static void Validate(string packagePath) {
            Dispatcher.Initialize();
            ContentManager.Initialize();
            using FileStream package = File.OpenRead(packagePath);
            SurvivalCraftModEntity builtIn = new(package);
            if (builtIn.IsDisabled) {
                throw new InvalidDataException($"{packagePath}: invalid built-in resource package metadata.");
            }
            ModsManager.SurvivalCraftModEntity = builtIn;
            ModsManager.ModList.Add(builtIn);
            builtIn.CombineContent();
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
            BlocksManager.InitializeBlocks(null);
            builtIn.LoadBlocksData();
            ValidateBlockModels(builtIn.PrepareBlockDefinitions());
            _ = builtIn.LoadCraftingRecipes().ToArray();
            EntityResourceManager.ValidateBlockReferences();

            ClothingSlot.Initialize();
            builtIn.LoadClothing(BlocksManager.GetBlock<ClothingBlock>(throwIfNotFound: true));
            PlayerStartLoadouts.Load();
            NewWorldDefaults.Create();
            YamlCreatureSpawnRules.Load(null);
        }

        static void ValidateBlockModels(IEnumerable<YamlBlockDefinition> definitions) {
            Dictionary<string, ModelData> models = new(StringComparer.Ordinal);
            string[] suffixes = new DaeModelReader().DefaultSuffix;
            foreach (YamlBlockDefinition definition in definitions) {
                if (definition.GetModelRequirement() is not { } requirement) {
                    continue;
                }
                (string model, string[] meshes) = requirement;
                if (!models.TryGetValue(model, out ModelData data)) {
                    ContentInfo content = suffixes.Select(suffix => ContentManager.Resources.GetValueOrDefault($"{model}.{suffix}"))
                        .FirstOrDefault(entry => entry != null);
                    if (content == null) {
                        throw new InvalidDataException($"{definition.Location}: missing block model '{model}'.");
                    }
                    try {
                        data = DaeModelReader.ReadModelData(content);
                    }
                    catch (Exception exception) {
                        throw new InvalidDataException($"{definition.Location}: could not read block model '{model}'.", exception);
                    }
                    models.Add(model, data);
                }
                if (meshes.Length == 0 && (data.Meshes.Count == 0 || data.Meshes[0].MeshParts.Count == 0)) {
                    throw new InvalidDataException($"{definition.Location}: block model '{model}' requires a first mesh with geometry.");
                }
                foreach (string mesh in meshes) {
                    if (!data.Meshes.Any(entry => entry.Name == mesh && entry.MeshParts.Count > 0)) {
                        throw new InvalidDataException($"{definition.Location}: block model '{model}' is missing required mesh '{mesh}' with geometry.");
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
