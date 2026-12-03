using YamlDotNet.RepresentationModel;

namespace Game {
    internal enum BlockTextureKind {
        Texture,
        Face,
        Part
    }

    internal readonly record struct BlockTextureBinding(BlockTextureKind Kind, string Role, string Variant, string Id);

    internal static class BlockTextureFields {
        public static bool IsTextureField(string field) => field is "Texture" or "FaceTextures" or "PartTextures" or "Variants";

        public static IEnumerable<BlockTextureBinding> Read(string field, YamlNode value, string variant = "") {
            if (field == "Texture") {
                yield return new BlockTextureBinding(BlockTextureKind.Texture, "", variant, ReadScalar(value));
                yield break;
            }
            if (field == "Variants") {
                foreach ((YamlNode key, YamlNode definition) in GetMapping(value, field).Children) {
                    string state = ReadScalar(key);
                    foreach ((YamlNode property, YamlNode data) in GetMapping(definition, state).Children) {
                        string name = ReadScalar(property);
                        if (name is not ("Texture" or "FaceTextures" or "PartTextures")) {
                            throw new InvalidDataException($"Unknown block texture field '{name}' in variant '{state}'.");
                        }
                        foreach (BlockTextureBinding binding in Read(name, data, state)) {
                            yield return binding;
                        }
                    }
                }
                yield break;
            }
            BlockTextureKind kind = field == "FaceTextures" ? BlockTextureKind.Face : BlockTextureKind.Part;
            foreach ((YamlNode key, YamlNode texture) in GetMapping(value, field).Children) {
                string role = ReadScalar(key);
                if (kind == BlockTextureKind.Face
                    && role is not ("Top" or "Side" or "Bottom" or "End" or "Front" or "Back" or "Wired" or "Unwired" or "Inventory")) {
                    throw new InvalidDataException($"Unknown block texture face '{role}'.");
                }
                yield return new BlockTextureBinding(kind, role, variant, ReadScalar(texture));
            }
        }

        static YamlMappingNode GetMapping(YamlNode node, string name) => node as YamlMappingNode
            ?? throw new InvalidDataException($"Expected a mapping for '{name}' at {node.Start}.");

        public static bool IsSlotField(string field) =>
            field is "DefaultTextureSlot" or "TopTextureSlot" or "SideTextureSlot" or "BottomTextureSlot";

        static string ReadScalar(YamlNode value) => value is YamlScalarNode { Value: string id } && id.Length > 0
            ? id
            : throw new InvalidDataException($"Expected a block texture ID at {value.Start}.");
    }
}
