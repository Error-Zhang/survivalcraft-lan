using System.Globalization;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal sealed class YamlBlockDrops {
        readonly Dictionary<string, Block> m_blocks = new(StringComparer.Ordinal);
        readonly List<(Block Block, string Location, YamlNode Definition)> m_pending = [];

        public void Add(string id, Block block, YamlNode definition, string source) {
            if (!m_blocks.TryAdd(id, block)) {
                throw new InvalidDataException($"{source}: duplicate block ID '{id}'.");
            }
            if (definition != null) {
                m_pending.Add((block, $"{source} ({id})", definition));
            }
        }

        public void Apply() {
            List<(Block Block, BlockDropTable Table)> resolved = new(m_pending.Count);
            foreach ((Block block, string location, YamlNode definition) in m_pending) {
                try {
                    resolved.Add((block, ReadTable(definition, block)));
                }
                catch (InvalidDataException exception) {
                    throw new InvalidDataException($"{location}: {exception.Message}", exception);
                }
            }
            foreach ((Block block, BlockDropTable table) in resolved) {
                block.SetDropTable(table);
            }
        }

        BlockDropTable ReadTable(YamlNode definition, Block block) {
            YamlMappingNode fields = ReadMapping(definition, "Drops");
            if (!fields.Children.TryGetValue(new YamlScalarNode("Alternatives"), out YamlNode alternatives)) {
                BlockDropOutcome outcome = ReadOutcome(fields, block, allowChance: false);
                // Preserve the random draw for ordinary drops that previously used scalar defaults.
                if (outcome is { Experience: null, Debris: null }
                    && (outcome.Items is [] or [{ Data: null, Quantity.Min: < 0, BlockIndex: not BuiltInBlocks.Air }])) {
                    outcome = outcome with { Experience = 0f };
                }
                return new BlockDropTable([outcome]);
            }
            if (fields.Children.Count != 1 || alternatives is not YamlSequenceNode sequence || sequence.Children.Count < 2) {
                throw new InvalidDataException("Drops.Alternatives requires at least two outcomes and occupies the whole drop table.");
            }
            BlockDropOutcome[] outcomes = sequence.Children
                .Select(outcome => ReadOutcome(ReadMapping(outcome, "Drop outcome"), block, allowChance: true)).ToArray();
            if (outcomes[^1].Chance != null || outcomes.SkipLast(1).Any(outcome => outcome.Chance == null)
                || outcomes.Take(outcomes.Length - 1).Sum(outcome => (double)outcome.Chance.Value) >= 1d) {
                throw new InvalidDataException("Drop outcomes before the fallback require chances with a sum below 1. Omit Chance on the last outcome.");
            }
            return new BlockDropTable(outcomes);
        }

        BlockDropOutcome ReadOutcome(YamlMappingNode definition, Block block, bool allowChance) {
            float? chance = null;
            float? experience = null;
            bool? debris = null;
            BlockDropItem[] items = [];
            foreach ((YamlNode key, YamlNode value) in definition.Children) {
                switch (ReadScalar(key)) {
                    case "Items":
                        if (value is not YamlSequenceNode sequence) {
                            throw new InvalidDataException("Drops.Items must be a sequence.");
                        }
                        items = sequence.Children.Select(item => ReadItem(ReadMapping(item, "Drop item"), block)).ToArray();
                        break;
                    case "Experience": experience = ReadQuantity(value, "Experience"); break;
                    case "Debris":
                        if (!bool.TryParse(ReadScalar(value), out bool showDebris)) {
                            throw new InvalidDataException("Drops.Debris must be true or false.");
                        }
                        debris = showDebris;
                        break;
                    case "Chance" when allowChance:
                        chance = ReadQuantity(value, "Chance");
                        if (chance <= 0f || chance >= 1f) {
                            throw new InvalidDataException("A drop outcome chance must be above 0 and below 1.");
                        }
                        break;
                    default: throw new InvalidDataException($"Unknown drop field '{key}'.");
                }
            }
            return new BlockDropOutcome(chance, items, experience, debris);
        }

        BlockDropItem ReadItem(YamlMappingNode definition, Block block) {
            string id = null;
            int? data = null;
            BlockDropQuantity count = new(1f);
            foreach ((YamlNode key, YamlNode value) in definition.Children) {
                switch (ReadScalar(key)) {
                    case "Block": id = ReadScalar(value); break;
                    case "Count": count = ReadItemCount(value); break;
                    case "Data":
                        if (!int.TryParse(ReadScalar(value), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                            || Terrain.ExtractData(Terrain.MakeBlockValue(BuiltInBlocks.Air, 0, parsed)) != parsed) {
                            throw new InvalidDataException($"Invalid drop data '{value}'.");
                        }
                        data = parsed;
                        break;
                    default: throw new InvalidDataException($"Unknown drop item field '{key}'.");
                }
            }
            if (id == "self") {
                return new BlockDropItem(block.BlockIndex, data, count);
            }
            if (id == null || !m_blocks.TryGetValue(id, out Block target)) {
                throw new InvalidDataException($"Unknown drop block ID '{id}'.");
            }
            return new BlockDropItem(target.BlockIndex, data, count);
        }

        static BlockDropQuantity ReadItemCount(YamlNode node) {
            if (node is not YamlSequenceNode range) {
                return new BlockDropQuantity(ReadQuantity(node, "Count"));
            }
            if (range.Children.Count != 2 || !ReadBound(range.Children[0], out int min)
                || !ReadBound(range.Children[1], out int max) || max < min) {
                throw new InvalidDataException("Drop Count ranges require two nonnegative integers in ascending order.");
            }
            return new BlockDropQuantity(0f, min, max);
        }

        static bool ReadBound(YamlNode node, out int value) =>
            int.TryParse(ReadScalar(node), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
            && value >= 0 && value < int.MaxValue;

        static float ReadQuantity(YamlNode node, string field) {
            if (!float.TryParse(ReadScalar(node), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                || !float.IsFinite(value) || value < 0f || value >= int.MaxValue) {
                throw new InvalidDataException($"Invalid drop {field} '{node}'.");
            }
            return value;
        }

        static YamlMappingNode ReadMapping(YamlNode node, string name) =>
            node as YamlMappingNode ?? throw new InvalidDataException($"{name} must be a mapping.");

        static string ReadScalar(YamlNode node) => node is YamlScalarNode { Value: string value } && value.Length > 0
            ? value
            : throw new InvalidDataException($"Expected a scalar drop field at {node.Start}.");
    }
}
