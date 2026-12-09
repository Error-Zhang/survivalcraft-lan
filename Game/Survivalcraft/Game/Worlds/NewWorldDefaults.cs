using System.Globalization;
using Engine;
using Engine.Serialization;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal static class NewWorldDefaults {
        const string SettingsAsset = "Worlds/010-Settings";
        const string PaletteAsset = "Worlds/020-Palette";

        public static WorldSettings Create() => Create(
            ContentManager.Get<string>(SettingsAsset, ".yml"),
            ContentManager.Get<string>(PaletteAsset, ".yml"),
            id => BlockRegistry.Current.GetBlockIndexById(id)
        );

        internal static WorldSettings Create(string settingsYaml, string paletteYaml, Func<string, int> resolveBlock) {
            Fields root = Fields.Parse(settingsYaml, SettingsAsset + ".yml");
            Fields gameplay = root.Section("Gameplay");
            Fields environment = root.Section("Environment");
            Fields terrain = root.Section("Terrain");
            Fields multiplayer = root.Section("Multiplayer");
            WorldSettings settings = new() {
                SessionRules = {
                    StartingPositionMode = gameplay.Read<StartingPositionMode>("StartingPositionMode"),
                    MaxOnlinePlayerCount = multiplayer.Read<ushort>("MaxOnlinePlayerCount"),
                    OpenToLan = multiplayer.Read<bool>("OpenToLan")
                },
                Rules = {
                    IsAdventureRespawnAllowed = gameplay.Read<bool>("IsAdventureRespawnAllowed"),
                    AreAdventureSurvivalMechanicsEnabled = gameplay.Read<bool>("AreAdventureSurvivalMechanicsEnabled"),
                    AreSupernaturalCreaturesEnabled = gameplay.Read<bool>("AreSupernaturalCreaturesEnabled"),
                    IsFriendlyFireEnabled = gameplay.Read<bool>("IsFriendlyFireEnabled"),
                    RecoveryFactor = gameplay.Read<float>("RecoveryFactor"),
                    RandomSpawnPosition = gameplay.Read<bool>("RandomSpawnPosition"),
                },
                EnvironmentRules = {
                    EnvironmentBehaviorMode = environment.Read<EnvironmentBehaviorMode>("EnvironmentBehaviorMode"),
                    TimeOfDayMode = environment.Read<TimeOfDayMode>("TimeOfDayMode"),
                    AreSeasonsChanging = environment.Read<bool>("AreSeasonsChanging"),
                    YearDays = environment.ReadPositive("YearDays"),
                    TimeOfYear = environment.ReadTimeOfYear(),
                    AreWeatherEffectsEnabled = environment.Read<bool>("AreWeatherEffectsEnabled"),
                    DaySpeed = environment.Read<float>("DaySpeed"),
                },
                TerrainRules = {
                    TerrainGenerationMode = terrain.Read<TerrainGenerationMode>("TerrainGenerationMode"),
                    IslandSize = terrain.ReadIslandSize(),
                    BiomeSize = terrain.ReadPositive("BiomeSize"),
                    TerrainLevel = terrain.Read<int>("TerrainLevel"),
                    ShoreRoughness = terrain.Read<float>("ShoreRoughness"),
                    TerrainBlockIndex = terrain.ReadBlock("TerrainBlock", resolveBlock),
                    TerrainOceanBlockIndex = terrain.ReadBlock("OceanBlock", resolveBlock),
                    TemperatureOffset = terrain.Read<float>("TemperatureOffset"),
                    HumidityOffset = terrain.Read<float>("HumidityOffset"),
                    SeaLevelOffset = terrain.Read<int>("SeaLevelOffset")
                }
            };
            settings.Rules.GameMode = gameplay.Read<GameMode>("GameMode");
            root.VerifyConsumed();
            gameplay.VerifyConsumed();
            environment.VerifyConsumed();
            terrain.VerifyConsumed();
            multiplayer.VerifyConsumed();

            Fields palette = Fields.Parse(paletteYaml, PaletteAsset + ".yml");
            Fields colors = palette.Section("Colors");
            for (int index = 0; index < WorldPalette.MaxColors; index++) {
                string key = index.ToString(CultureInfo.InvariantCulture);
                string[] rgb = colors.ReadArray(key, 3);
                settings.Palette.Colors[index] = new Color(
                    colors.ParseValue<byte>(rgb[0], key),
                    colors.ParseValue<byte>(rgb[1], key),
                    colors.ParseValue<byte>(rgb[2], key)
                );
            }
            palette.VerifyConsumed();
            colors.VerifyConsumed();
            return settings;
        }

        sealed class Fields {
            readonly Dictionary<string, YamlNode> m_entries;
            readonly string m_path;

            Fields(YamlNode node, string path) {
                m_path = path;
                if (node is not YamlMappingNode mapping) {
                    throw new InvalidDataException($"{path}: expected a mapping.");
                }
                m_entries = mapping.Children.ToDictionary(pair => Scalar(pair.Key, path), pair => pair.Value, StringComparer.Ordinal);
            }

            public static Fields Parse(string content, string path) {
                YamlStream yaml = new();
                try {
                    yaml.Load(new StringReader(content));
                }
                catch (YamlException error) {
                    throw new InvalidDataException($"{path}: invalid YAML.", error);
                }
                if (yaml.Documents.Count != 1) {
                    throw new InvalidDataException($"{path}: expected one YAML document.");
                }
                return new Fields(yaml.Documents[0].RootNode, path);
            }

            public Fields Section(string key) => new(Take(key), $"{m_path}/{key}");

            public T Read<T>(string key) => ParseValue<T>(Scalar(Take(key), $"{m_path}/{key}"), key);

            public float ReadPositive(string key) {
                float value = Read<float>(key);
                return value > 0f ? value : throw new InvalidDataException($"{m_path}/{key}: expected a positive number.");
            }

            public float ReadTimeOfYear() {
                const string key = "TimeOfYear";
                string text = Scalar(Take(key), $"{m_path}/{key}");
                if (text == nameof(WorldSeasonCalculator.MidSummer)) {
                    return WorldSeasonCalculator.MidSummer;
                }
                float value = ParseValue<float>(text, key);
                return value is >= 0f and < 1f ? value : throw new InvalidDataException($"{m_path}/{key}: expected MidSummer or a number in [0, 1).");
            }

            public Vector2 ReadIslandSize() {
                const string key = "IslandSize";
                string[] size = ReadArray(key, 2);
                Vector2 value = new(ParseValue<float>(size[0], key), ParseValue<float>(size[1], key));
                return value.X > 0f && value.Y > 0f ? value : throw new InvalidDataException($"{m_path}/{key}: dimensions must be positive.");
            }

            public int ReadBlock(string key, Func<string, int> resolveBlock) {
                string id = Scalar(Take(key), $"{m_path}/{key}");
                int index = resolveBlock(id);
                return index > 0 ? index : throw new InvalidDataException($"{m_path}/{key}: unknown terrain block '{id}'.");
            }

            public string[] ReadArray(string key, int length) {
                string path = $"{m_path}/{key}";
                if (Take(key) is not YamlSequenceNode sequence || sequence.Children.Count != length) {
                    throw new InvalidDataException($"{path}: expected an array with {length} items.");
                }
                return sequence.Children.Select(item => Scalar(item, path)).ToArray();
            }

            public T ParseValue<T>(string text, string key) {
                bool valid = HumanReadableConverter.TryConvertFromString(text, out T value);
                if (!valid || (value is float number && !float.IsFinite(number))
                    || (value is Enum option && !Enum.IsDefined(typeof(T), option))) {
                    throw new InvalidDataException($"{m_path}/{key}: invalid {typeof(T).Name} value '{text}'.");
                }
                return value;
            }

            public void VerifyConsumed() {
                if (m_entries.Count > 0) {
                    throw new InvalidDataException($"{m_path}: unknown field '{m_entries.Keys.First()}'.");
                }
            }

            YamlNode Take(string key) =>
                m_entries.Remove(key, out YamlNode value) ? value : throw new InvalidDataException($"{m_path}: missing '{key}'.");

            static string Scalar(YamlNode node, string path) =>
                node is YamlScalarNode { Value: string value } && !string.IsNullOrWhiteSpace(value)
                    ? value : throw new InvalidDataException($"{path}: expected a non-empty scalar.");
        }
    }
}
