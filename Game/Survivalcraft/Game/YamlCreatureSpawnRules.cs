using System.Globalization;
using Engine;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal static class YamlCreatureSpawnRules {
        readonly record struct SpawnPoint(SubsystemCreatureSpawn Subsystem, Point3 Point) {
            public Terrain Terrain => Subsystem.m_subsystemTerrain.Terrain;
            public float ShoreDistance => Subsystem.m_subsystemTerrain.TerrainContentsGenerator.CalculateOceanShoreDistance(Point.X, Point.Z);
            public int Ground => Game.Terrain.ExtractContents(Terrain.GetCellValueFast(Point.X, Point.Y - 1, Point.Z));
        }

        public static List<SubsystemCreatureSpawn.CreatureType> Load(SubsystemCreatureSpawn subsystem, string content, string source) {
            YamlStream stream = new();
            try {
                stream.Load(new StringReader(content));
            }
            catch (YamlException exception) {
                throw new InvalidDataException($"Could not read creature spawn rules in '{source}'.", exception);
            }
            if (stream.Documents.Count != 1) {
                throw new InvalidDataException($"Expected one YAML document in '{source}'.");
            }
            List<SubsystemCreatureSpawn.CreatureType> rules = [];
            foreach ((YamlNode nameNode, YamlNode ruleNode) in Mapping(stream.Documents[0].RootNode, source).Children) {
                string name = Scalar(nameNode, source);
                string location = $"{source}/{name}";
                YamlMappingNode rule = Mapping(ruleNode, location);
                CheckFields(rule, location, "Location", "RandomSpawn", "Conditions", "Weight", "Entity", "Count");
                SpawnLocationType spawnLocation = Get(rule, "Location") is YamlNode locationNode
                    ? Scalar(locationNode, location) switch {
                        "Surface" => SpawnLocationType.Surface,
                        "Cave" => SpawnLocationType.Cave,
                        "Water" => SpawnLocationType.Water,
                        _ => throw new InvalidDataException($"{location}: expected Surface, Cave or Water.")
                    }
                    : SpawnLocationType.Surface;
                bool randomSpawn = ReadBoolean(rule, "RandomSpawn", location);
                Func<SpawnPoint, bool> conditions = ReadConditions(Get(rule, "Conditions"), location);
                float weight = ReadNumber(Require(rule, "Weight", location), $"{location}/Weight");
                if (weight <= 0) {
                    throw new InvalidDataException($"{location}: Weight must be positive.");
                }
                string entity = Scalar(Require(rule, "Entity", location), $"{location}/Entity");
                int count = Get(rule, "Count") is YamlNode countNode ? ReadCount(countNode, $"{location}/Count") : 1;
                rules.Add(new SubsystemCreatureSpawn.CreatureType(name, spawnLocation, randomSpawn, false) {
                    SpawnSuitabilityFunction = (_, point) => conditions(new SpawnPoint(subsystem, point)) ? weight : 0f,
                    SpawnFunction = (type, point) => subsystem.SpawnCreatures(type, entity, point, count).Count
                });
            }
            return rules;
        }

        static Func<SpawnPoint, bool> ReadConditions(YamlNode node, string location) {
            if (node == null) {
                return _ => true;
            }
            List<Func<SpawnPoint, bool>> conditions = [];
            foreach ((YamlNode field, YamlNode value) in Mapping(node, location).Children) {
                string name = Scalar(field, location);
                string conditionLocation = $"{location}/Conditions/{name}";
                conditions.Add(name switch {
                    "Humidity" => ReadRange(value, conditionLocation, p => p.Terrain.GetHumidity(p.Point.X, p.Point.Z)),
                    "Temperature" => ReadRange(value, conditionLocation, p => p.Terrain.GetTemperature(p.Point.X, p.Point.Z)),
                    "ShoreDistance" => ReadRange(value, conditionLocation, p => p.ShoreDistance),
                    "Height" => ReadRange(value, conditionLocation, p => p.Point.Y),
                    "AtSurface" => ReadBool(value, conditionLocation)
                        ? p => p.Point.Y >= p.Terrain.GetTopHeight(p.Point.X, p.Point.Z)
                        : p => p.Point.Y < p.Terrain.GetTopHeight(p.Point.X, p.Point.Z),
                    "Ground" => ReadGround(value, conditionLocation),
                    _ => throw new InvalidDataException($"{location}: unknown condition '{name}'.")
                });
            }
            return point => {
                foreach (Func<SpawnPoint, bool> condition in conditions) {
                    if (!condition(point)) {
                        return false;
                    }
                }
                return true;
            };
        }

        static Func<SpawnPoint, bool> ReadRange(YamlNode node, string location, Func<SpawnPoint, float> read) {
            YamlMappingNode range = Mapping(node, location);
            CheckFields(range, location, "Min", "Max", "MinExclusive", "MaxExclusive");
            YamlNode inclusiveMin = Get(range, "Min");
            YamlNode inclusiveMax = Get(range, "Max");
            YamlNode exclusiveMin = Get(range, "MinExclusive");
            YamlNode exclusiveMax = Get(range, "MaxExclusive");
            YamlNode lower = inclusiveMin ?? exclusiveMin;
            YamlNode upper = inclusiveMax ?? exclusiveMax;
            if ((lower == null && upper == null) || (inclusiveMin != null && exclusiveMin != null) || (inclusiveMax != null && exclusiveMax != null)) {
                throw new InvalidDataException($"{location}: specify at least one bound and only one of each inclusive and exclusive bound.");
            }
            float min = lower != null ? ReadNumber(lower, location) : float.NegativeInfinity;
            float max = upper != null ? ReadNumber(upper, location) : float.PositiveInfinity;
            if (min > max || (min == max && (exclusiveMin != null || exclusiveMax != null))) {
                throw new InvalidDataException($"{location}: range has no values.");
            }
            return point => {
                float value = read(point);
                return (lower == null || (inclusiveMin != null ? value >= min : value > min))
                    && (upper == null || (inclusiveMax != null ? value <= max : value < max));
            };
        }

        static Func<SpawnPoint, bool> ReadGround(YamlNode node, string location) {
            YamlMappingNode ground = Mapping(node, location);
            CheckFields(ground, location, "Blocks", "Leaves");
            int[] blocks = Get(ground, "Blocks") is YamlNode blockNode
                ? Sequence(blockNode, location).Children.Select(block => ResolveBlock(block, location)).ToArray()
                : [];
            bool leaves = ReadBoolean(ground, "Leaves", location);
            if (blocks.Length == 0 && !leaves) {
                throw new InvalidDataException($"{location}: specify at least one block or Leaves: true.");
            }
            return point => {
                int contents = point.Ground;
                return (leaves && BlocksManager.Blocks[contents] is LeavesBlock) || Array.IndexOf(blocks, contents) >= 0;
            };
        }

        static int ResolveBlock(YamlNode node, string location) {
            string id = Scalar(node, location);
            int index = BlocksManager.GetBlockIndexById(id);
            return index >= 0 ? index : throw new InvalidDataException($"{location}: unknown block ID '{id}'.");
        }

        static YamlMappingNode Mapping(YamlNode node, string location) =>
            node as YamlMappingNode ?? throw new InvalidDataException($"{location}: expected a mapping.");

        static YamlSequenceNode Sequence(YamlNode node, string location) =>
            node is YamlSequenceNode { Children.Count: > 0 } sequence
                ? sequence : throw new InvalidDataException($"{location}: expected a non-empty sequence.");

        static string Scalar(YamlNode node, string location) =>
            node is YamlScalarNode { Value: string value } && !string.IsNullOrWhiteSpace(value)
                ? value : throw new InvalidDataException($"{location}: expected a non-empty scalar.");

        static YamlNode Get(YamlMappingNode fields, string name) =>
            fields.Children.TryGetValue(new YamlScalarNode(name), out YamlNode value) ? value : null;

        static YamlNode Require(YamlMappingNode fields, string name, string location) =>
            Get(fields, name) ?? throw new InvalidDataException($"{location}: missing field '{name}'.");

        static void CheckFields(YamlMappingNode fields, string location, params string[] allowed) {
            foreach (YamlNode field in fields.Children.Keys) {
                string name = Scalar(field, location);
                if (!allowed.Contains(name)) {
                    throw new InvalidDataException($"{location}: unknown field '{name}'.");
                }
            }
        }

        static float ReadNumber(YamlNode node, string location) =>
            float.TryParse(Scalar(node, location), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && float.IsFinite(value)
                ? value : throw new InvalidDataException($"{location}: expected a finite number.");

        static int ReadCount(YamlNode node, string location) =>
            int.TryParse(Scalar(node, location), NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value > 0
                ? value : throw new InvalidDataException($"{location}: expected a positive integer.");

        static bool ReadBoolean(YamlMappingNode fields, string name, string location) =>
            Get(fields, name) is YamlNode node && ReadBool(node, $"{location}/{name}");

        static bool ReadBool(YamlNode node, string location) => Scalar(node, location) switch {
            "true" => true,
            "false" => false,
            _ => throw new InvalidDataException($"{location}: expected true or false.")
        };
    }
}
