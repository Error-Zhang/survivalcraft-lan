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

        public static List<SubsystemCreatureSpawn.CreatureType> Load(SubsystemCreatureSpawn subsystem) {
            const string directory = "CreatureSpawns";
            HashSet<string> names = new(StringComparer.Ordinal);
            List<SubsystemCreatureSpawn.CreatureType> rules = [];
            foreach (ContentInfo file in ContentManager.List(directory)
                .Where(file => file.ContentSuffix == ".yml" && !file.ContentPath.AsSpan(directory.Length + 1).Contains('/'))
                .OrderBy(file => file.Filename, StringComparer.Ordinal)) {
                string content = ContentManager.Get<string>(file.ContentPath, file.ContentSuffix);
                foreach (SubsystemCreatureSpawn.CreatureType rule in Load(subsystem, content, file.AbsolutePath)) {
                    if (!names.Add(rule.Name)) {
                        throw new InvalidDataException($"{file.AbsolutePath}: duplicate creature spawn rule '{rule.Name}'.");
                    }
                    rules.Add(rule);
                }
            }
            if (rules.Count == 0) {
                throw new InvalidDataException($"No creature spawn rules found in '{directory}'.");
            }
            return rules;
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
                CheckFields(rule, location, "Location", "RandomSpawn", "ConstantSpawn", "Conditions",
                    "Weight", "Weights", "Entity", "Count", "Spawns", "Herd", "Choose", "SelectByBottom");
                SpawnLocationType spawnLocation = Get(rule, "Location") is YamlNode locationNode
                    ? Scalar(locationNode, location) switch {
                        "Surface" => SpawnLocationType.Surface,
                        "Cave" => SpawnLocationType.Cave,
                        "Water" => SpawnLocationType.Water,
                        _ => throw new InvalidDataException($"{location}: expected Surface, Cave or Water.")
                    }
                    : SpawnLocationType.Surface;
                bool randomSpawn = ReadBoolean(rule, "RandomSpawn", location);
                bool constantSpawn = ReadBoolean(rule, "ConstantSpawn", location);
                Func<SpawnPoint, bool> conditions = ReadConditions(Get(rule, "Conditions"), location);
                Func<SpawnPoint, float> weight = ReadWeights(rule, location);
                var spawn = ReadSpawn(rule, name, location);
                rules.Add(new SubsystemCreatureSpawn.CreatureType(name, spawnLocation, randomSpawn, constantSpawn) {
                    SpawnSuitabilityFunction = (_, point) => {
                        SpawnPoint candidate = new(subsystem, point);
                        return conditions(candidate) ? weight(candidate) : 0f;
                    },
                    SpawnFunction = (type, point) => spawn(type, new SpawnPoint(subsystem, point))
                });
            }
            return rules;
        }

        static Func<SpawnPoint, float> ReadWeights(YamlMappingNode rule, string location) {
            YamlNode fixedWeight = Get(rule, "Weight");
            YamlNode weights = Get(rule, "Weights");
            if ((fixedWeight == null) == (weights == null)) {
                throw new InvalidDataException($"{location}: specify exactly one of Weight and Weights.");
            }
            if (fixedWeight != null) {
                float weight = ReadPositiveWeight(fixedWeight, $"{location}/Weight");
                return _ => weight;
            }
            List<(Func<SpawnPoint, bool> Matches, float Weight)> bands = [];
            foreach (YamlNode node in Sequence(weights, $"{location}/Weights").Children) {
                string bandLocation = $"{location}/Weights/{bands.Count + 1}";
                YamlMappingNode band = Mapping(node, bandLocation);
                CheckFields(band, bandLocation, "Conditions", "Weight");
                bands.Add((ReadConditions(Get(band, "Conditions"), bandLocation),
                    ReadPositiveWeight(Require(band, "Weight", bandLocation), bandLocation)));
            }
            return point => {
                foreach (var band in bands) {
                    if (band.Matches(point)) {
                        return band.Weight;
                    }
                }
                return 0f;
            };
        }

        static float ReadPositiveWeight(YamlNode node, string location) {
            float weight = ReadNumber(node, location);
            return weight > 0 ? weight : throw new InvalidDataException($"{location}: Weight must be positive.");
        }

        static Func<SubsystemCreatureSpawn.CreatureType, SpawnPoint, int> ReadSpawn(YamlMappingNode rule, string ruleId, string location) {
            string[] modes = ["Entity", "Spawns", "Herd", "Choose", "SelectByBottom"];
            string[] specified = modes.Where(mode => Get(rule, mode) != null).ToArray();
            if (specified.Length > 1 || (specified.Length == 1 && specified[0] != "Entity" && Get(rule, "Count") != null)) {
                throw new InvalidDataException($"{location}: specify at most one of {string.Join(", ", modes)}. Count applies to single-entity rules.");
            }
            string mode = specified.SingleOrDefault() ?? "Entity";
            string modeLocation = $"{location}/{mode}";
            YamlNode node = Get(rule, mode);
            switch (mode) {
                case "Spawns": return ReadSpawns(node, modeLocation);
                case "Herd": return ReadHerd(node, modeLocation);
                case "Choose": {
                    string[] entities = Sequence(node, modeLocation).Children
                        .Select((entity, index) => ReadEntity(entity, $"{modeLocation}/{index + 1}")).ToArray();
                    return (type, point) => Spawn(type, point, entities[point.Subsystem.m_random.Int(0, entities.Length - 1)], 1);
                }
                case "SelectByBottom": return ReadBottomSelection(node, modeLocation);
                default: {
                    string entity = ValidateEntity(node == null ? ruleId : Scalar(node, modeLocation), modeLocation);
                    Func<Random, int> count = ReadCount(Get(rule, "Count"), $"{location}/Count");
                    return (type, point) => Spawn(type, point, entity, count(point.Subsystem.m_random));
                }
            }
        }

        static Func<SubsystemCreatureSpawn.CreatureType, SpawnPoint, int> ReadSpawns(YamlNode node, string location) {
            List<(string Entity, Func<Random, int> Count, float? Chance, Func<SpawnPoint, bool> Matches)> entries = [];
            foreach (YamlNode entry in Sequence(node, location).Children) {
                string entryLocation = $"{location}/{entries.Count + 1}";
                YamlMappingNode fields = Mapping(entry, entryLocation);
                CheckFields(fields, entryLocation, "Entity", "Count", "Chance", "Conditions");
                float? chance = Get(fields, "Chance") is YamlNode chanceNode ? ReadNumber(chanceNode, entryLocation) : null;
                if (chance is <= 0f or > 1f) {
                    throw new InvalidDataException($"{entryLocation}: Chance must be greater than zero and at most one.");
                }
                entries.Add((
                    ReadEntity(Require(fields, "Entity", entryLocation), $"{entryLocation}/Entity"),
                    ReadCount(Get(fields, "Count"), $"{entryLocation}/Count"),
                    chance,
                    ReadConditions(Get(fields, "Conditions"), entryLocation)
                ));
            }
            return (type, point) => {
                int total = 0;
                Random random = point.Subsystem.m_random;
                foreach (var entry in entries) {
                    if (entry.Matches(point) && (entry.Chance == null || random.Float(0f, 1f) < entry.Chance.Value)) {
                        total += Spawn(type, point, entry.Entity, entry.Count(random));
                    }
                }
                return total;
            };
        }

        static Func<SubsystemCreatureSpawn.CreatureType, SpawnPoint, int> ReadHerd(YamlNode node, string location) {
            YamlMappingNode herd = Mapping(node, location);
            CheckFields(herd, location, "Count", "First", "Remainder");
            Func<Random, int> totalCount = ReadCount(Require(herd, "Count", location), $"{location}/Count");
            string firstLocation = $"{location}/First";
            YamlMappingNode first = Mapping(Require(herd, "First", location), firstLocation);
            CheckFields(first, firstLocation, "Entity", "Count");
            string firstEntity = ReadEntity(Require(first, "Entity", firstLocation), $"{firstLocation}/Entity");
            Func<Random, int> firstCount = ReadCount(Get(first, "Count"), $"{firstLocation}/Count");
            string remainder = ReadEntity(Require(herd, "Remainder", location), $"{location}/Remainder");
            return (type, point) => {
                Random random = point.Subsystem.m_random;
                int total = totalCount(random);
                int firstSize = Math.Min(firstCount(random), total);
                return Spawn(type, point, firstEntity, firstSize) + Spawn(type, point, remainder, total - firstSize);
            };
        }

        static Func<SubsystemCreatureSpawn.CreatureType, SpawnPoint, int> ReadBottomSelection(YamlNode node, string location) {
            YamlMappingNode selection = Mapping(node, location);
            CheckFields(selection, location, "StartBlock", "Blocks", "Default");
            int startBlock = ResolveBlock(Require(selection, "StartBlock", location), $"{location}/StartBlock");
            string defaultEntity = ReadEntity(Require(selection, "Default", location), $"{location}/Default");
            Dictionary<int, string> entities = [];
            foreach ((YamlNode block, YamlNode entity) in Mapping(Require(selection, "Blocks", location), $"{location}/Blocks").Children) {
                string blockLocation = $"{location}/Blocks/{Scalar(block, location)}";
                if (!entities.TryAdd(ResolveBlock(block, blockLocation), ReadEntity(entity, blockLocation))) {
                    throw new InvalidDataException($"{location}: multiple entries resolve to block '{block}'.");
                }
            }
            if (entities.Count == 0) {
                throw new InvalidDataException($"{location}: specify at least one block and entity.");
            }
            return (type, point) => {
                var (x, y, z) = (point.Point.X, point.Point.Y, point.Point.Z);
                Terrain terrain = point.Terrain;
                if (terrain.GetCellContents(x, y, z) == startBlock) {
                    for (int below = y - 1; below > 0; below--) {
                        if (entities.TryGetValue(terrain.GetCellContents(x, below, z), out string entity)) {
                            return Spawn(type, point, entity, 1);
                        }
                    }
                }
                return Spawn(type, point, defaultEntity, 1);
            };
        }

        static int Spawn(SubsystemCreatureSpawn.CreatureType type, SpawnPoint point, string entity, int count) =>
            point.Subsystem.SpawnCreatures(type, entity, point.Point, count).Count;

        static string ReadEntity(YamlNode node, string location) => ValidateEntity(Scalar(node, location), location);

        static string ValidateEntity(string name, string location) =>
            DatabaseManager.FindEntityValuesDictionary(name, false) != null
                ? name
                : throw new InvalidDataException($"{location}: unknown entity template '{name}'.");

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
                    "CellLight" => ReadRange(value, conditionLocation, p => p.Terrain.GetCellLightFast(p.Point.X, p.Point.Y + 1, p.Point.Z)),
                    "SkyLight" => ReadRange(value, conditionLocation, p => p.Subsystem.m_subsystemSky.SkyLightIntensity),
                    "AtSurface" => ReadBool(value, conditionLocation)
                        ? p => p.Point.Y >= p.Terrain.GetTopHeight(p.Point.X, p.Point.Z)
                        : p => p.Point.Y < p.Terrain.GetTopHeight(p.Point.X, p.Point.Z),
                    "Ground" => ReadGround(value, conditionLocation),
                    "Any" => ReadAny(value, conditionLocation),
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

        static Func<SpawnPoint, bool> ReadAny(YamlNode node, string location) {
            var alternatives = Sequence(node, location).Children.Select(branch => ReadConditions(branch, location)).ToArray();
            return point => {
                foreach (var alternative in alternatives) {
                    if (alternative(point)) {
                        return true;
                    }
                }
                return false;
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
            bool hasLower = lower != null;
            bool hasUpper = upper != null;
            bool includeLower = inclusiveMin != null;
            bool includeUpper = inclusiveMax != null;
            return point => {
                float value = read(point);
                return (!hasLower || (includeLower ? value >= min : value > min))
                    && (!hasUpper || (includeUpper ? value <= max : value < max));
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
                return (leaves && BlockRegistry.Current.Blocks[contents] is LeavesBlock) || Array.IndexOf(blocks, contents) >= 0;
            };
        }

        static int ResolveBlock(YamlNode node, string location) {
            string id = Scalar(node, location);
            int index = BlockRegistry.Current.GetBlockIndexById(id);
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

        static Func<Random, int> ReadCount(YamlNode node, string location) {
            if (node == null) {
                return _ => 1;
            }
            if (node is YamlSequenceNode { Children.Count: 2 } range) {
                int min = ReadPositiveInteger(range.Children[0], location);
                int max = ReadPositiveInteger(range.Children[1], location);
                if (min > max) {
                    throw new InvalidDataException($"{location}: count range must be in ascending order.");
                }
                return random => random.Int(min, max);
            }
            int count = ReadPositiveInteger(node, location);
            return _ => count;
        }

        static int ReadPositiveInteger(YamlNode node, string location) =>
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
