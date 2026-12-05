using System.Globalization;
using Engine;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal sealed class YamlEggTypes {
        readonly List<(EggBlock Block, string Location, YamlNode Definition)> m_pending = [];

        public void Add(Block block, YamlNode definition, string source) {
            if (definition == null) {
                return;
            }
            if (block is not EggBlock eggBlock) {
                throw new InvalidDataException($"{source}: EggTypes is only valid for EggBlock.");
            }
            m_pending.Add((eggBlock, source, definition));
        }

        public void Apply() {
            foreach ((EggBlock block, string location, YamlNode definition) in m_pending) {
                block.SetYamlEggTypes(ReadTypes(definition, location));
            }
        }

        static List<EggBlock.EggType> ReadTypes(YamlNode definition, string location) {
            if (definition is not YamlSequenceNode sequence || sequence.Children.Count == 0) {
                throw new InvalidDataException($"{location}: EggTypes must be a non-empty sequence.");
            }
            List<EggBlock.EggType> result = [];
            HashSet<int> ids = [];
            foreach (YamlNode entry in sequence.Children) {
                if (entry is not YamlMappingNode fields) {
                    throw new InvalidDataException($"{location}: each EggTypes entry must be a mapping.");
                }
                int id = ReadInt(fields, "Id", location);
                if (!ids.Add(id) || id is < 0 or > 4095) {
                    throw new InvalidDataException($"{location}: egg type ID {id} is duplicated or outside 0..4095.");
                }
                string creature = ReadString(fields, "Creature", location);
                if (DatabaseManager.FindEntityValuesDictionary(creature, false) == null) {
                    throw new InvalidDataException($"{location}/EggTypes/{id}/Creature: unknown entity template '{creature}'.");
                }
                string displayName = ReadString(fields, "DisplayName", location);
                string textureId = ReadString(fields, "Texture", location);
                YamlSequenceNode color = ReadSequence(fields, "Color", location, 3, 4);
                YamlSequenceNode scaleUv = ReadSequence(fields, "ScaleUV", location, 2, 2);
                result.Add(new EggBlock.EggType {
                    EggTypeIndex = id,
                    TemplateName = creature,
                    ShowEgg = ReadBool(fields, "ShowEgg", location),
                    DisplayName = displayName,
                    NutritionalValue = ReadFloat(fields, "NutritionalValue", location),
                    TextureSlot = BlockTextureAtlas.GetSlot(textureId),
                    Color = new Color(
                        ReadByte(color.Children[0], location),
                        ReadByte(color.Children[1], location),
                        ReadByte(color.Children[2], location),
                        color.Children.Count == 4 ? ReadByte(color.Children[3], location) : byte.MaxValue
                    ),
                    ScaleUV = new Vector2(
                        ReadFloat(scaleUv.Children[0], location),
                        ReadFloat(scaleUv.Children[1], location)
                    ),
                    SwapUV = ReadBool(fields, "SwapUV", location),
                    Scale = ReadFloat(fields, "Scale", location)
                });
            }
            return result;
        }

        static YamlNode Get(YamlMappingNode fields, string name, string location) =>
            fields.Children.TryGetValue(new YamlScalarNode(name), out YamlNode value)
                ? value
                : throw new InvalidDataException($"{location}: missing EggTypes field '{name}'.");

        static string ReadString(YamlMappingNode fields, string name, string location) =>
            Get(fields, name, location) is YamlScalarNode { Value: string value } && value.Length > 0
                ? value
                : throw new InvalidDataException($"{location}: EggTypes field '{name}' must be a non-empty string.");

        static int ReadInt(YamlMappingNode fields, string name, string location) =>
            int.TryParse(ReadString(fields, name, location), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? value
                : throw new InvalidDataException($"{location}: EggTypes field '{name}' must be an integer.");

        static float ReadFloat(YamlMappingNode fields, string name, string location) =>
            ReadFloat(Get(fields, name, location), location);

        static float ReadFloat(YamlNode node, string location) =>
            float.TryParse(ReadScalar(node, location), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                && float.IsFinite(value)
                ? value
                : throw new InvalidDataException($"{location}: EggTypes value '{node}' must be a finite number.");

        static bool ReadBool(YamlMappingNode fields, string name, string location) =>
            bool.TryParse(ReadString(fields, name, location), out bool value)
                ? value
                : throw new InvalidDataException($"{location}: EggTypes field '{name}' must be true or false.");

        static YamlSequenceNode ReadSequence(YamlMappingNode fields, string name, string location, int minimum, int maximum) {
            if (Get(fields, name, location) is not YamlSequenceNode sequence
                || sequence.Children.Count < minimum
                || sequence.Children.Count > maximum) {
                throw new InvalidDataException($"{location}: EggTypes field '{name}' has an invalid length.");
            }
            return sequence;
        }

        static byte ReadByte(YamlNode node, string location) {
            int value = int.TryParse(ReadScalar(node, location), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                ? parsed
                : -1;
            return value is >= 0 and <= 255
                ? (byte)value
                : throw new InvalidDataException($"{location}: egg color component must be between 0 and 255.");
        }

        static string ReadScalar(YamlNode node, string location) =>
            node is YamlScalarNode { Value: string value } ? value : throw new InvalidDataException($"{location}: expected an EggTypes scalar.");
    }
}
