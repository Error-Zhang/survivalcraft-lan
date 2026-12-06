using System.Reflection;

namespace Game {
    internal sealed class ModBlockDefinitions {
        public readonly List<YamlBlockDefinition> Definitions = [];
        public readonly Dictionary<string, Func<object>> Factories = new(StringComparer.Ordinal);
        public readonly HashSet<Type> BoundTypes = [];

        public static ModBlockDefinitions Read(ModEntity owner) {
            ModBlockDefinitions result = new();
            string package = owner.modInfo?.PackageName;
            if (string.IsNullOrEmpty(package)) {
                return result;
            }

            string directory = $"Assets/Blocks/{package}/";
            Dictionary<string, string> files = new(StringComparer.Ordinal);
            owner.GetFiles(".yml", (path, stream) => {
                if (path.StartsWith(directory, StringComparison.Ordinal) && !path.AsSpan(directory.Length).Contains('/')) {
                    files[path] = ModsManager.StreamToString(stream);
                }
            });
            foreach ((string path, string content) in files.OrderBy(entry => entry.Key, StringComparer.Ordinal)) {
                string name = Path.GetFileNameWithoutExtension(path);
                if (name.Length <= 4 || name[3] != '-' || !char.IsAsciiDigit(name[0])
                    || !char.IsAsciiDigit(name[1]) || !char.IsAsciiDigit(name[2])) {
                    throw new InvalidDataException($"{path}: expected a block file name in the format 000-Category.yml.");
                }
                foreach (YamlBlockDefinition definition in YamlBlockDefinition.Read(content, path, name[4..], result.Definitions.Count + 1)) {
                    ValidateOwner(definition.Id, definition.Location);
                    result.Definitions.Add(definition);
                }
            }

            HashSet<string> declared = result.Definitions.Select(definition => definition.Id).ToHashSet(StringComparer.Ordinal);
            foreach (Type type in owner.BlockTypes) {
                if (type.GetCustomAttribute<BlockIdAttribute>(inherit: false) is not { } binding) {
                    continue;
                }
                ValidateOwner(binding.Id, type.FullName);
#pragma warning disable IL2072
                if (!declared.Contains(binding.Id) || !result.Factories.TryAdd(binding.Id, () => Activator.CreateInstance(type))) {
#pragma warning restore IL2072
                    throw new InvalidDataException($"{type.FullName}: BlockId '{binding.Id}' requires a unique YAML definition and binding.");
                }
                result.BoundTypes.Add(type);
            }
            return result;

            void ValidateOwner(string id, string location) {
                if (id == null || !id.StartsWith(package + ":", StringComparison.Ordinal) || !YamlBlockDefinition.IsResourceId(id)) {
                    throw new InvalidDataException($"{location}: block IDs must use the package namespace '{package}:'.");
                }
            }
        }
    }
}
