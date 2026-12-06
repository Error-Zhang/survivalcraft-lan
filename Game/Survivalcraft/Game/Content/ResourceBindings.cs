using GameEntitySystem;
using TemplatesDatabase;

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

    internal static partial class ResourceBindings {
        internal sealed record Binding<TAttribute>(Type Type, TAttribute Attribute, Func<object> Factory);
        internal delegate SubsystemCreatureSpawn.CreatureType CreatureRuleFactory(SubsystemCreatureSpawn subsystem, ValuesDictionary values);

        internal static readonly IReadOnlyDictionary<string, Binding<BlockIdAttribute>> Blocks = CreateBlocks();
        internal static readonly IReadOnlyDictionary<string, Func<object>> BlockFactories = Blocks.ToDictionary(entry => entry.Key, entry => entry.Value.Factory,
            StringComparer.Ordinal);
        internal static readonly IReadOnlyDictionary<string, Binding<ComponentTemplateAttribute>> Components =
            CreateComponents();
        internal static readonly IReadOnlyDictionary<string, Binding<SubsystemTemplateAttribute>> Subsystems =
            CreateSubsystems();
        internal static readonly IReadOnlyDictionary<string, TemplateTypeBinding> TemplateBindings = Components.Values
            .Select(binding => new TemplateTypeBinding(binding.Type, binding.Factory))
            .Concat(Subsystems.Values.Select(binding => new TemplateTypeBinding(binding.Type, binding.Factory)))
            .ToDictionary(binding => binding.Type.FullName, StringComparer.Ordinal);
        internal static readonly IReadOnlyDictionary<Type, CreatureRuleFactory> CreatureRuleFactories = CreateCreatureRuleFactories();
    }
}
