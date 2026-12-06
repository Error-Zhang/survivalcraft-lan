using System.Globalization;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;

namespace Game {
    public static class CraftingRecipesManager {
        public static List<CraftingRecipe> m_recipes = [];
        public static List<CraftingRecipe> Recipes => m_recipes;
        public static string fName = "CraftingRecipesManager";

        static readonly ConditionalWeakTable<BlockRegistrySnapshot, RecipeCatalog> s_catalogs = new();
        static volatile PublishedCatalog s_current = new(BlockRegistrySnapshot.Empty, new RecipeCatalog([], []));

        /// <summary>在游戏线程修改 <see cref="Recipes"/> 后，发布供合成和配方手册读取的新快照。</summary>
        public static void PublishRecipes() {
            PublishedCatalog current = s_current;
            Publish(current.Registry, current.Catalog.WithRecipes(m_recipes));
        }

        /// <summary>
        ///     启用等级限制
        ///     Mod在初始化时，设置为false可以让物品合成不受玩家等级限制
        /// </summary>
        public static bool EnableLevelRestrictions = true;

        public static void Initialize() {
            BlockRegistrySnapshot registry = BlockRegistry.Current;
            List<CraftingRecipe> recipes = registry.Recipes.Select(recipe => recipe.CreateLocalizedRecipe()).ToList();
            IAdHocCraftingRecipeProvider[] adHocProviders = registry.Blocks.OfType<IAdHocCraftingRecipeProvider>().ToArray();
            foreach (IProceduralCraftingRecipeProvider provider in registry.Blocks.OfType<IProceduralCraftingRecipeProvider>()) {
                recipes.AddRange(provider.GetProceduralCraftingRecipes());
            }
            m_recipes = recipes;
            bool sort = true;
            ModsManager.HookAction(
                "CraftingRecipesManagerInitialize",
                loader => {
                    loader.CraftingRecipesManagerInitialize(m_recipes, ref sort);
                    return false;
                }
            );
            if (sort) {
                m_recipes.Sort(
                    delegate (CraftingRecipe r1, CraftingRecipe r2) {
                        int result = Comparer<int>.Default.Compare(r1.DisplayOrder, r2.DisplayOrder);
                        if (result == 0) {
                            int y = r1.Ingredients.Count(s => !string.IsNullOrEmpty(s));
                            int x = r2.Ingredients.Count(s => !string.IsNullOrEmpty(s));
                            return Comparer<int>.Default.Compare(x, y);
                        }
                        return result;
                    }
                );
            }
            ModsManager.HookAction(
                "CraftingRecipesManagerInitialized",
                loader => {
                    loader.CraftingRecipesManagerInitialized();
                    return false;
                }
            );
            Publish(registry, new RecipeCatalog(m_recipes, adHocProviders));
        }

        static void Publish(BlockRegistrySnapshot registry, RecipeCatalog catalog) {
            s_catalogs.AddOrUpdate(registry, catalog);
            s_current = new PublishedCatalog(registry, catalog);
        }

        internal static int CountRecipesFor(long resultValue) => s_current.Catalog.CountFor(resultValue);

        internal static IEnumerable<CraftingRecipe> GetRecipesFor(long resultValue) => s_current.Catalog.GetFor(resultValue);

        public static CraftingRecipe FindMatchingRecipe(SubsystemTerrain terrain, string[] ingredients, float heatLevel, float playerLevel) =>
            FindMatchingRecipe(terrain.RuntimeServices.BlockRegistry, terrain, ingredients, heatLevel, playerLevel);

        internal static CraftingRecipe FindMatchingRecipe(BlockRegistrySnapshot registry, SubsystemTerrain terrain, string[] ingredients,
            float heatLevel, float playerLevel) {
            if (ingredients.All(string.IsNullOrEmpty)) {
                return null;
            }
            if (!s_catalogs.TryGetValue(registry, out RecipeCatalog catalog)) {
                throw new InvalidOperationException("Recipes have not been published for this block registry.");
            }
            CraftingRecipe craftingRecipe = null;
            foreach (IAdHocCraftingRecipeProvider provider in catalog.AdHocProviders) {
                CraftingRecipe adHocCraftingRecipe = provider.GetAdHocCraftingRecipe(terrain, ingredients, heatLevel, playerLevel);
                if (adHocCraftingRecipe != null
                    && MatchRecipe(adHocCraftingRecipe.Ingredients, ingredients)) {
                    craftingRecipe = adHocCraftingRecipe;
                    break;
                }
            }
            craftingRecipe ??= catalog.FindMatch(ingredients);
            if (craftingRecipe != null) {
                if (heatLevel < craftingRecipe.RequiredHeatLevel) {
                    craftingRecipe = !(heatLevel > 0f)
                        ? new CraftingRecipe { Message = LanguageControl.Get(fName, 0) }
                        : new CraftingRecipe { Message = LanguageControl.Get(fName, 1) };
                }
                else if (playerLevel < craftingRecipe.RequiredPlayerLevel && EnableLevelRestrictions) {
                    craftingRecipe = !(craftingRecipe.RequiredHeatLevel > 0f)
                        ? new CraftingRecipe { Message = string.Format(LanguageControl.Get(fName, 2), craftingRecipe.RequiredPlayerLevel) }
                        : new CraftingRecipe { Message = string.Format(LanguageControl.Get(fName, 3), craftingRecipe.RequiredPlayerLevel) };
                }
            }
            return craftingRecipe;
        }

        sealed record PublishedCatalog(BlockRegistrySnapshot Registry, RecipeCatalog Catalog);

        sealed class RecipeCatalog(IEnumerable<CraftingRecipe> recipes, IAdHocCraftingRecipeProvider[] adHocProviders) {
            readonly CraftingRecipe[] m_recipes = recipes.Select(recipe => recipe.Copy()).ToArray();

            public ReadOnlySpan<IAdHocCraftingRecipeProvider> AdHocProviders => adHocProviders;

            public RecipeCatalog WithRecipes(IEnumerable<CraftingRecipe> recipes) => new(recipes, adHocProviders);

            public int CountFor(long value) => m_recipes.Count(recipe => recipe.ResultValue == value);

            public IEnumerable<CraftingRecipe> GetFor(long value) =>
                m_recipes.Where(recipe => recipe.ResultValue == value).Select(recipe => recipe.Copy());

            public CraftingRecipe FindMatch(string[] ingredients) {
                foreach (CraftingRecipe recipe in m_recipes) {
                    string[] required = ModsManager.ModHooks.ContainsKey("MatchRecipe")
                        ? (string[])recipe.Ingredients.Clone()
                        : recipe.Ingredients;
                    if (MatchRecipe(required, ingredients)) {
                        return recipe.Copy();
                    }
                }
                return null;
            }
        }

        public static long DecodeResult(string result) {
            bool flag2 = false;
            long result2 = 0;
            ModsManager.HookAction(
                "DecodeResult",
                modLoader => {
                    result2 = modLoader.DecodeResult(result, out flag2);
                    return flag2;
                }
            );
            if (flag2) {
                return result2;
            }
            if (string.IsNullOrEmpty(result)) {
                return 0;
            }

            string blockId = result;
            int data = 0;
            int separator = result.LastIndexOf(':');
            if (separator >= 0 && int.TryParse(result.AsSpan(separator + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedData)) {
                if (unchecked((uint)parsedData) > VoxelValue.MaximumData) {
                    throw new InvalidDataException($"Block result '{result}' must use data between 0 and {VoxelValue.MaximumData}.");
                }
                blockId = result[..separator];
                data = parsedData;
            }

            BlockRegistrySnapshot registry = BlockRegistry.Current;
            int blockIndex = registry.GetBlockIndexById(blockId);
            if (blockIndex < 0) {
                blockIndex = registry.GetBlockIndex(blockId, true);
            }
            return Terrain.MakeBlockValue(blockIndex, 0, data);
        }

        public static void DecodeIngredient(string ingredient, out string craftingId, out int? data) {
            bool flag2 = false;
            string craftingId_R = string.Empty;
            int? data_R = null;
            ModsManager.HookAction(
                "DecodeIngredient",
                modLoader => {
                    modLoader.DecodeIngredient(ingredient, out craftingId_R, out data_R, out flag2);
                    return flag2;
                }
            );
            if (flag2) {
                craftingId = craftingId_R;
                data = data_R;
                return;
            }
            int separator = ingredient.LastIndexOf(':');
            if (separator >= 0 && int.TryParse(ingredient.AsSpan(separator + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)) {
                craftingId = ingredient[..separator];
                data = value;
                return;
            }
            craftingId = ingredient;
            data = null;
        }

        public static bool MatchRecipe(string[] requiredIngredients, string[] actualIngredients) {
            bool flag2 = false;
            bool result = false;
            ModsManager.HookAction(
                "MatchRecipe",
                modLoader => {
                    result = modLoader.MatchRecipe(requiredIngredients, actualIngredients, out flag2);
                    return flag2;
                }
            );
            if (flag2) {
                return result;
            }
            if (actualIngredients.Length > 9) {
                return false;
            }
            string[] array = new string[9];
            for (int i = 0; i < 2; i++) {
                bool flip = i != 0;
                for (int j = -4; j <= 2; j++) {
                    for (int k = -4; k <= 2; k++) {
                        if (!TransformRecipe(array, requiredIngredients, k, j, flip)) {
                            continue;
                        }
                        bool flag = true;
                        for (int l = 0; l < 9; l++) {
                            if (l == actualIngredients.Length
                                || !CompareIngredients(array[l], actualIngredients[l])) {
                                flag = false;
                                break;
                            }
                        }
                        if (flag) {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        public static bool TransformRecipe(string[] transformedIngredients, string[] ingredients, int shiftX, int shiftY, bool flip) {
            for (int i = 0; i < 9; i++) {
                transformedIngredients[i] = null;
            }
            for (int j = 0; j < 3; j++) {
                for (int k = 0; k < 3; k++) {
                    int num = (flip ? 3 - k - 1 : k) + shiftX;
                    int num2 = j + shiftY;
                    string text = ingredients[k + j * 3];
                    if (num >= 0
                        && num2 >= 0
                        && num < 3
                        && num2 < 3) {
                        transformedIngredients[num + num2 * 3] = text;
                    }
                    else if (!string.IsNullOrEmpty(text)) {
                        return false;
                    }
                }
            }
            return true;
        }

        public static bool CompareIngredients(string requiredIngredient, string actualIngredient) {
            if (requiredIngredient == null) {
                return actualIngredient == null;
            }
            if (actualIngredient == null) {
                //return requiredIngredient == null;
                return false;
            }
            DecodeIngredient(requiredIngredient, out string craftingId, out int? data);
            DecodeIngredient(actualIngredient, out string craftingId2, out int? data2);
            if (!data2.HasValue) {
                throw new InvalidOperationException("Actual ingredient data not specified.");
            }
            if (craftingId == craftingId2) {
                if (!data.HasValue) {
                    return true;
                }
                return data.Value == data2.Value;
            }
            return false;
        }
    }
}
