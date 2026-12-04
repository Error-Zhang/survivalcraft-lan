using System.Globalization;
using YamlDotNet.RepresentationModel;

namespace Game {
    public sealed class YamlBlockDisplay {
        private readonly Dictionary<string, BlockDisplay> m_items = new(StringComparer.Ordinal);

        private sealed class BlockDisplay {
            public string Category;
            public int Order;
        }

        public void Load(string content, string source) {
            YamlStream document = new();
            document.Load(new StringReader(content));
            if (document.Documents.Count != 1
                || document.Documents[0].RootNode is not YamlMappingNode root
                || !TryGet(root, "Display", out YamlNode displayNode)
                || displayNode is not YamlMappingNode display) {
                throw new InvalidDataException($"Block display resource '{source}' must contain a Display mapping.");
            }

            foreach ((YamlNode categoryNode, YamlNode itemsNode) in display.Children) {
                string category = Scalar(categoryNode, source);
                if (itemsNode is not YamlMappingNode items) {
                    throw new InvalidDataException($"Block display category '{category}' in '{source}' must contain a mapping.");
                }
                List<(string Id, int? Order)> entries = [];
                foreach ((YamlNode idNode, YamlNode valueNode) in items.Children) {
                    string id = Scalar(idNode, source);
                    int? order = null;
                    if (valueNode is YamlMappingNode value) {
                        if (TryGet(value, "Order", out YamlNode orderNode)) {
                            if (!int.TryParse(Scalar(orderNode, source), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedOrder)) {
                                throw new InvalidDataException($"Block display entry '{id}' in '{source}' has an invalid Order.");
                            }
                            order = parsedOrder;
                        }
                    }
                    else if (valueNode is YamlScalarNode { Value: string scalar } && !string.IsNullOrEmpty(scalar)
                        ) {
                        if (!int.TryParse(scalar, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedOrder)) {
                            throw new InvalidDataException($"Block display entry '{id}' in '{source}' has an invalid Order.");
                        }
                        order = parsedOrder;
                    }
                    entries.Add((id, order));
                }
                for (int i = 0; i < entries.Count; i++) {
                    (string id, int? explicitOrder) = entries[i];
                    int order = explicitOrder ?? GetAutomaticOrder(entries, i);
                    if (!m_items.TryAdd(id, new BlockDisplay { Category = category, Order = order })) {
                        throw new InvalidDataException($"Block display entry '{id}' is defined more than once.");
                    }
                }
            }
        }

        private static int GetAutomaticOrder(List<(string Id, int? Order)> entries, int index) {
            int previous = -1;
            int next = -1;
            for (int i = index - 1; i >= 0; i--) {
                if (entries[i].Order.HasValue) {
                    previous = i;
                    break;
                }
            }
            for (int i = index + 1; i < entries.Count; i++) {
                if (entries[i].Order.HasValue) {
                    next = i;
                    break;
                }
            }
            if (previous < 0 && next < 0) {
                return (index + 1) * 10;
            }
            if (previous < 0) {
                return entries[next].Order.Value - (next - index) * 10;
            }
            if (next < 0) {
                return entries[previous].Order.Value + (index - previous) * 10;
            }
            return entries[previous].Order.Value
                + (entries[next].Order.Value - entries[previous].Order.Value) * (index - previous) / (next - previous);
        }

        public (string Category, int Order) Get(string id, string source) {
            if (m_items.TryGetValue(id, out BlockDisplay display)) {
                return (display.Category, display.Order);
            }
            throw new InvalidDataException($"Block '{id}' has no display configuration in '{source}'.");
        }

        private static bool TryGet(YamlMappingNode mapping, string key, out YamlNode value) =>
            mapping.Children.TryGetValue(new YamlScalarNode(key), out value);

        private static string Scalar(YamlNode node, string source) {
            if (node is YamlScalarNode { Value: string value }) {
                return value;
            }
            throw new InvalidDataException($"Block display resource '{source}' contains a non-scalar value.");
        }
    }
}
