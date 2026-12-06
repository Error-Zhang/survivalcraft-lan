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
        public void AddDrops(BlockRegistrySnapshot registry, Random random, List<BlockDropValue> drops, int data, bool stackItems, bool includeExperience) {
            foreach (BlockDropItem item in Items) {
                int count = item.Quantity.Roll(random, rollWholeNumbers: !stackItems);
                AddItems(drops, Terrain.MakeBlockValue(item.BlockIndex, 0, item.Data ?? data), count, stackItems);
            }
            if (includeExperience && Experience is float experience) {
                AddExperience(registry, random, drops, experience, rollWholeNumbers: !stackItems);
            }
        }

        internal static void AddItems(List<BlockDropValue> drops, long value, int count, bool stackItems) {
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

        internal static void AddExperience(BlockRegistrySnapshot registry, Random random, List<BlockDropValue> drops, float experience, bool rollWholeNumbers) {
            int count = new BlockDropQuantity(experience).Roll(random, rollWholeNumbers);
            AddItems(drops, Terrain.MakeBlockValue(registry.BuiltIn.Experience), count, stackItems: false);
        }
    }

    public sealed class BlockDropTable {
        readonly BlockDropOutcome[] m_outcomes;

        internal BlockDropTable(BlockDropOutcome[] outcomes) => m_outcomes = outcomes;

        internal static BlockDropTable Empty { get; } = new([new BlockDropOutcome(null, [], 0f, null)]);

        public bool IsConfigured => this != Empty;

        internal bool Roll(BlockRegistrySnapshot registry, Random random, int toolLevel, float requiredToolLevel, bool defaultDebris, List<BlockDropValue> drops) {
            bool showDebris = (m_outcomes.Length == 1 ? m_outcomes[0].Debris : null) ?? defaultDebris;
            if (toolLevel >= requiredToolLevel) {
                BlockDropOutcome outcome = Choose(random);
                outcome.AddDrops(registry, random, drops, 0, stackItems: false, includeExperience: true);
                showDebris = outcome.Debris ?? showDebris;
            }
            return showDebris;
        }

        public bool AddStateDrops(BlockRegistrySnapshot registry, Random random, List<BlockDropValue> drops, int data, int fallbackContents = 0,
            bool includeExperience = true) {
            if (!IsConfigured) {
                if (fallbackContents != 0) {
                    drops.Add(new BlockDropValue { Value = Terrain.MakeBlockValue(fallbackContents, 0, data), Count = 1 });
                }
                return true;
            }

            BlockDropOutcome outcome = Choose(random);
            outcome.AddDrops(registry, random, drops, data, stackItems: true, includeExperience);
            return outcome.Debris ?? true;
        }

        BlockDropOutcome Choose(Random random) {
            if (m_outcomes.Length == 1) {
                return m_outcomes[0];
            }
            float roll = random.Float();
            float cumulativeChance = 0f;
            foreach (BlockDropOutcome outcome in m_outcomes) {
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

        public double ExpectedExperience {
            get {
                double expected = 0d;
                double remainingChance = 1d;
                foreach (BlockDropOutcome outcome in m_outcomes) {
                    double chance = outcome.Chance is float probability ? probability : remainingChance;
                    expected += chance * (outcome.Experience ?? 0f);
                    remainingChance -= chance;
                }
                return expected;
            }
        }
    }
}
