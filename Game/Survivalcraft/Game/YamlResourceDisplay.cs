using System.Globalization;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal sealed class YamlResourceDisplay {
        internal readonly record struct Entry(string Category, int Position);

        private readonly Dictionary<string, Entry> m_entries = new(StringComparer.Ordinal);
        private readonly List<string> m_categories = [];
        private readonly string m_source;

        public IReadOnlyList<string> Categories => m_categories;

        public YamlResourceDisplay(string content, string source) {
            m_source = source;
            YamlStream document = new();
            document.Load(new StringReader(content));
            if (document.Documents.Count != 1
                || document.Documents[0].RootNode is not YamlMappingNode root
                || root.Children.Count != 1
                || !root.Children.TryGetValue(new YamlScalarNode("Display"), out YamlNode displayNode)
                || displayNode is not YamlMappingNode display) {
                throw new InvalidDataException($"Display resource '{source}' must contain a Display mapping.");
            }

            foreach ((YamlNode categoryNode, YamlNode entriesNode) in display.Children) {
                if (categoryNode is not YamlScalarNode { Value: { Length: > 0 } category }
                    || entriesNode is not YamlMappingNode entries) {
                    throw new InvalidDataException($"Expected a category mapping at {categoryNode.Start} in '{source}'.");
                }

                m_categories.Add(category);
                int? lastAnchor = null;
                foreach ((YamlNode idNode, YamlNode orderNode) in entries.Children) {
                    if (idNode is not YamlScalarNode { Value: { Length: > 0 } id }
                        || orderNode is not YamlScalarNode { Value: string order }) {
                        throw new InvalidDataException($"Expected an ID and order at {idNode.Start} in '{source}'.");
                    }
                    if (order != "_") {
                        if (!int.TryParse(order, NumberStyles.Integer, CultureInfo.InvariantCulture, out int anchor)
                            || anchor <= lastAnchor) {
                            throw new InvalidDataException($"Expected '_' or an increasing order for '{category}.{id}' in '{source}'.");
                        }
                        lastAnchor = anchor;
                    }

                    // Increasing anchors leave every automatic entry in declaration order, even when a gap has more entries than integers.
                    if (!m_entries.TryAdd(id, new Entry(category, m_entries.Count + 1))) {
                        throw new InvalidDataException($"Display entry '{id}' is defined more than once in '{source}'.");
                    }
                }
            }
        }

        public bool TryGet(string id, out Entry entry) => m_entries.TryGetValue(id, out entry);

        public void ValidateReferences(Func<string, bool> exists) {
            foreach (string id in m_entries.Keys) {
                if (!exists(id)) {
                    throw new InvalidDataException($"{m_source}: display entry '{id}' has no definition.");
                }
            }
        }
    }
}
