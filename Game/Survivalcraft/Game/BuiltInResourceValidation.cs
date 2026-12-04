#if WINDOWS
using Engine;
using Game.Animation;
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
            builtIn.BlockTypes.AddRange(ResourceBindings.Blocks.Values.Select(binding => binding.Type));

            DatabaseManager.Load(builtIn.LoadDatabase());
            AnimationDriverRegistration.Register();
            AnimationResources.Load();
            ValidateEntityAnimations();

            using Stream atlasLayout = ContentManager.GetStream(BlocksTexturesManager.DefaultAtlasAsset + ".json")
                ?? throw new InvalidDataException($"{packagePath}: missing generated block atlas layout.");
            BlockTextureAtlas.Load(atlasLayout);
            BlocksManager.InitializeBlocks(null);
            builtIn.LoadBlocksData();
            _ = builtIn.LoadCraftingRecipes().ToArray();
            EntityResourceManager.ValidateBlockReferences();

            ClothingSlot.Initialize();
            builtIn.LoadClothing(BlocksManager.GetBlock<ClothingBlock>(throwIfNotFound: true));
            PlayerStartLoadouts.Load();
            NewWorldDefaults.Create();
            YamlCreatureSpawnRules.Load(null);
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
