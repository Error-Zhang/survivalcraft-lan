using System.Reflection;
using GameEntitySystem;

namespace Game {
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public abstract class ResourceBindingAttribute(string id) : Attribute {
        public string Id { get; } = id;
    }

    public sealed class BlockIdAttribute(string id) : ResourceBindingAttribute(id) { }

    internal sealed class ComponentTemplateAttribute(string id) : ResourceBindingAttribute(id) { }

    internal sealed class SubsystemTemplateAttribute(string id) : ResourceBindingAttribute(id) {
        public bool OptionalMount { get; set; }
    }

    internal static class ResourceBindings {
        internal sealed record Binding<TAttribute>(Type Type, TAttribute Attribute);

#pragma warning disable IL2026
        static readonly Type[] s_gameTypes = typeof(ResourceBindings).Assembly.GetTypes();
#pragma warning restore IL2026

        internal static readonly IReadOnlyDictionary<string, Binding<BlockIdAttribute>> Blocks = Read<Block, BlockIdAttribute>(false);
        internal static readonly IReadOnlyDictionary<string, Type> BlockTypes = Blocks.ToDictionary(entry => entry.Key, entry => entry.Value.Type,
            StringComparer.Ordinal);
        internal static readonly IReadOnlyDictionary<string, Binding<ComponentTemplateAttribute>> Components =
            Read<Component, ComponentTemplateAttribute>(false);
        internal static readonly IReadOnlyDictionary<string, Binding<SubsystemTemplateAttribute>> Subsystems =
            Read<Subsystem, SubsystemTemplateAttribute>(true);

        static Dictionary<string, Binding<TAttribute>> Read<TBase, TAttribute>(bool requireBinding)
            where TAttribute : ResourceBindingAttribute {
            Dictionary<string, Binding<TAttribute>> bindings = new(StringComparer.Ordinal);
            foreach (Type type in s_gameTypes) {
                TAttribute attribute = type.GetCustomAttribute<TAttribute>(inherit: false);
                if (!type.IsSubclassOf(typeof(TBase)) || type.IsAbstract || type.ContainsGenericParameters) {
                    if (attribute != null) {
                        throw new InvalidDataException($"'{type.FullName}' cannot use {typeof(TAttribute).Name}.");
                    }
                    continue;
                }
                if (attribute == null) {
                    if (requireBinding) {
                        throw new InvalidDataException($"'{type.FullName}' is missing {typeof(TAttribute).Name}.");
                    }
                    continue;
                }
                if (string.IsNullOrWhiteSpace(attribute.Id) || attribute.Id.Any(char.IsWhiteSpace) || attribute.Id.Contains('/')) {
                    throw new InvalidDataException($"'{type.FullName}' has an invalid resource ID '{attribute.Id}'.");
                }
                if (!bindings.TryAdd(attribute.Id, new(type, attribute))) {
                    throw new InvalidDataException(
                        $"Resource ID '{attribute.Id}' is bound to '{bindings[attribute.Id].Type.FullName}' and '{type.FullName}'."
                    );
                }
            }
            return bindings;
        }
    }
}
