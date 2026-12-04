namespace Game {
    internal readonly record struct BlockDropQuantity(float Expected, int Min = -1, int Max = -1) {
        public int Roll(Random random, bool rollWholeNumbers) {
            if (Min >= 0) {
                return random.Int(Min, Max);
            }
            int whole = (int)Expected;
            return (rollWholeNumbers || Expected != whole) && random.Bool(Expected - whole) ? whole + 1 : whole;
        }
    }

    internal readonly record struct BlockDropItem(int BlockIndex, int? Data, BlockDropQuantity Quantity);

    internal sealed record BlockDropOutcome(float? Chance, BlockDropItem[] Items, float? Experience, bool? Debris) {
        public void AddDrops(Random random, List<BlockDropValue> drops, int data, bool stackItems, bool includeExperience) {
            foreach (BlockDropItem item in Items) {
                int count = item.Quantity.Roll(random, rollWholeNumbers: !stackItems);
                AddItems(drops, Terrain.MakeBlockValue(item.BlockIndex, 0, item.Data ?? data), count, stackItems);
            }
            if (includeExperience && Experience is float experience) {
                AddExperience(random, drops, experience, rollWholeNumbers: !stackItems);
            }
        }

        internal static void AddItems(List<BlockDropValue> drops, int value, int count, bool stackItems) {
            if (stackItems) {
                if (count > 0) {
                    drops.Add(new BlockDropValue { Value = value, Count = count });
                }
                return;
            }
            for (int i = 0; i < count; i++) {
                drops.Add(new BlockDropValue { Value = value, Count = 1 });
            }
        }

        internal static void AddExperience(Random random, List<BlockDropValue> drops, float experience, bool rollWholeNumbers) {
            int count = new BlockDropQuantity(experience).Roll(random, rollWholeNumbers);
            AddItems(drops, Terrain.MakeBlockValue(ExperienceBlock.Index), count, stackItems: false);
        }
    }

    internal sealed class BlockDropTable(BlockDropOutcome[] outcomes) {
        public bool? DefaultDebris => outcomes.Length == 1 ? outcomes[0].Debris : null;

        public BlockDropOutcome Choose(Random random) {
            if (outcomes.Length == 1) {
                return outcomes[0];
            }
            float roll = random.Float();
            float cumulativeChance = 0f;
            foreach (BlockDropOutcome outcome in outcomes) {
                if (outcome.Chance is not float chance) {
                    return outcome;
                }
                cumulativeChance += chance;
                if (roll < cumulativeChance) {
                    return outcome;
                }
            }
            throw new InvalidOperationException("The block drop table has no fallback outcome.");
        }

        public bool TryGetDefaultFields(out int contents, out float count, out float experience) {
            contents = 0;
            count = 1f;
            experience = 0f;
            if (outcomes is not [{ Chance: null, Debris: null } outcome] || outcome.Items.Length > 1) {
                return false;
            }
            if (outcome.Items is [BlockDropItem item]) {
                if (item.Data.HasValue || item.Quantity.Min >= 0 || item.BlockIndex == 0) {
                    return false;
                }
                contents = item.BlockIndex;
                count = item.Quantity.Expected;
            }
            experience = outcome.Experience ?? 0f;
            return true;
        }
    }
}
