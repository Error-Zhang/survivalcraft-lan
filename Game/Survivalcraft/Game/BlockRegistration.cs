using System.Reflection;

namespace Game {
    internal sealed class BlockRegistration(Block block, string resourceId, string packageName, int originalIndex) {
        public Block Block { get; } = block;
        public string ResourceId { get; } = resourceId;
        public string PackageName { get; } = packageName;
        public int OriginalIndex { get; } = originalIndex;
        public bool RequestsFixedIndex { get; init; }
        public bool IsBuiltIn { get; init; }
        public bool HasTypeBinding { get; init; }
        public FieldInfo LegacyIndexField { get; init; }
        public YamlBlockDefinition Definition { get; init; }
        public Action<Func<string, int>> ResolveReferences { get; init; }
    }
}
