using Engine;
using Engine.Serialization;
using Survivalcraft.Simulation;
using TemplatesDatabase;

namespace Game {
    public class WorldPalette : WorldPaletteData {
        public const string fName = "WorldPalette";

        public WorldPalette() {
            Names = LanguageControl.jsonNode[fName]["Colors"].AsArray().Select(x => x.ToString()).ToArray();
        }

        public WorldPalette(ValuesDictionary valuesDictionary) {
            string[] array = valuesDictionary.GetValue("Colors", new string(';', 15)).Split(';');
            if (array.Length != MaxColors) {
                throw new InvalidOperationException(LanguageControl.Get(fName, 0));
            }
            Colors = array.Select((s, i) => !string.IsNullOrEmpty(s) ? HumanReadableConverter.ConvertFromString<Color>(s) : DefaultColors[i])
                .ToArray();
            string[] array2 = valuesDictionary.GetValue("Names", new string(';', 15)).Split(';');
            if (array2.Length != MaxColors) {
                throw new InvalidOperationException(LanguageControl.Get(fName, 1));
            }
            Names = array2.Select((s, i) => !string.IsNullOrEmpty(s) ? s : LanguageControl.GetWorldPalette(i)).ToArray();
            string[] names = Names;
            int num = 0;
            while (true) {
                if (num < names.Length) {
                    if (!VerifyColorName(names[num])) {
                        break;
                    }
                    num++;
                    continue;
                }
                return;
            }
            throw new InvalidOperationException(LanguageControl.Get(fName, 2));
        }

        public ValuesDictionary Save() {
            ValuesDictionary valuesDictionary = new();
            string value = string.Join(
                ";",
                Colors.Select((c, i) => !(c == DefaultColors[i]) ? HumanReadableConverter.ConvertToString(c) : string.Empty)
            );
            string value2 = string.Join(";", Names.Select((n, i) => !(n == LanguageControl.Get(fName, i)) ? n : string.Empty));
            valuesDictionary.SetValue("Colors", value);
            valuesDictionary.SetValue("Names", value2);
            return valuesDictionary;
        }

        public void CopyTo(WorldPalette palette) {
            palette.Colors = Colors.ToArray();
            palette.Names = Names.ToArray();
        }

    }
}
