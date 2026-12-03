using YamlDotNet.RepresentationModel;

namespace Game {
    internal static class BlockTextureFields {
        static string GetSlotField(string field) => field switch {
            "Texture" => "DefaultTextureSlot",
            "Top" => "TopTextureSlot",
            "Side" => "SideTextureSlot",
            "Bottom" => "BottomTextureSlot",
            _ => throw new InvalidDataException($"Unknown block texture field '{field}'.")
        };

        public static IEnumerable<(string FieldName, string TextureId)> Read(string field, YamlNode value) {
            if (field == "Texture") {
                yield return (GetSlotField(field), ReadTextureId(value));
                yield break;
            }
            if (value is not YamlMappingNode mapping) {
                throw new InvalidDataException("FaceTextures must contain Top, Side or Bottom.");
            }
            foreach ((YamlNode face, YamlNode texture) in mapping.Children) {
                yield return (GetSlotField(ReadTextureId(face)), ReadTextureId(texture));
            }
        }

        public static bool IsSlotField(string field) =>
            field is "DefaultTextureSlot" or "TopTextureSlot" or "SideTextureSlot" or "BottomTextureSlot";

        static string ReadTextureId(YamlNode value) => value is YamlScalarNode { Value: string id } && id.Length > 0
            ? id
            : throw new InvalidDataException($"Expected a block texture ID at {value.Start}.");
    }
}
