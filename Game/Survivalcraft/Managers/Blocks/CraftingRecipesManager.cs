using System.Globalization;
using Engine;

namespace Game {
    public static class CraftingRecipesManager {
        public static List<CraftingRecipe> m_recipes = [];
        public static List<CraftingRecipe> Recipes => m_recipes;
        public static string fName = "CraftingRecipesManager";

        static IAdHocCraftingRecipeProvider[] s_adHocProviders = [];

        /// <summary>
        ///     启用等级限制
        ///     Mod在初始化时，设置为false可以让物品合成不受玩家等级限制
        /// </summary>
        public static bool EnableLevelRestrictions = true;

        public static void Initialize() {
            m_recipes.Clear();
            m_recipes.AddRange(BlockRegistry.Current.Recipes.Select(recipe => recipe.CreateLocalizedRecipe()));
            s_adHocProviders = BlockRegistry.Current.Blocks.OfType<IAdHocCraftingRecipeProvider>().ToArray();
            foreach (IProceduralCraftingRecipeProvider provider in BlockRegistry.Current.Blocks.OfType<IProceduralCraftingRecipeProvider>()) {
                m_recipes.AddRange(provider.GetProceduralCraftingRecipes());
            }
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
        }

        public static CraftingRecipe FindMatchingRecipe(SubsystemTerrain terrain, string[] ingredients, float heatLevel, float playerLevel) {
            if (ingredients.All(string.IsNullOrEmpty)) {
                return null;
            }
            CraftingRecipe craftingRecipe = null;
            foreach (IAdHocCraftingRecipeProvider provider in s_adHocProviders) {
                CraftingRecipe adHocCraftingRecipe = provider.GetAdHocCraftingRecipe(terrain, ingredients, heatLevel, playerLevel);
                if (adHocCraftingRecipe != null
                    && MatchRecipe(adHocCraftingRecipe.Ingredients, ingredients)) {
                    craftingRecipe = adHocCraftingRecipe;
                    break;
                }
            }
            if (craftingRecipe == null) {
                foreach (CraftingRecipe recipe in Recipes) {
                    if (MatchRecipe(recipe.Ingredients, ingredients)) {
                        craftingRecipe = recipe;
                        break;
                    }
                }
            }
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

        public static int DecodeResult(string result) {
            bool flag2 = false;
            int result2 = 0;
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
            if (!string.IsNullOrEmpty(result)) {
                string[] array = result.Split([':'], StringSplitOptions.None);
                int blockIndex = BlockRegistry.Current.GetBlockIndex(array[0], true);
                return Terrain.MakeBlockValue(blockIndex, 0, array.Length == 2 ? int.Parse(array[1], CultureInfo.InvariantCulture) : 0);
            }
            return 0;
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
