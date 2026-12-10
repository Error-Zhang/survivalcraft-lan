using System.Reflection;
using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("BlockBehaviors")]
    public class SubsystemBlockBehaviors : Subsystem {
        public SubsystemBlockBehavior[][] m_blockBehaviorsByContents;

        readonly List<SubsystemBlockBehavior> m_blockBehaviors = [];

        SubsystemBlockBehavior[][] m_useBehaviorsByContents;
        GameRuntimeServices m_runtime;

        public ReadOnlyList<SubsystemBlockBehavior> BlockBehaviors => new(m_blockBehaviors);

        internal void SetBehaviorsForTesting(IEnumerable<SubsystemBlockBehavior> behaviors) {
            ArgumentNullException.ThrowIfNull(behaviors);
            m_blockBehaviors.Clear();
            m_blockBehaviors.AddRange(behaviors);
        }

        public SubsystemBlockBehavior[] GetBlockBehaviors(int contents) => m_blockBehaviorsByContents[contents];

        public int GetUsePriority(long value, ComponentMiner miner) {
            int contents = Terrain.ExtractContents(value);
            foreach (SubsystemBlockBehavior behavior in m_useBehaviorsByContents[contents]) {
                if (behavior.CanUse(miner)) {
                    return m_runtime.BlockRegistry.Blocks[contents].Properties.Interaction.PriorityUse;
                }
            }
            return 0;
        }

        public override void BindDependencies() => m_runtime = GameRuntimeServices.ForProject(Project);

        public override void Load(ValuesDictionary valuesDictionary) {
            BlockRegistrySnapshot blockRegistry = m_runtime.BlockRegistry;
            m_blockBehaviorsByContents = new SubsystemBlockBehavior[blockRegistry.Blocks.Length][];
            m_useBehaviorsByContents = new SubsystemBlockBehavior[m_blockBehaviorsByContents.Length][];
            List<SubsystemBlockBehavior>[] byContents = new List<SubsystemBlockBehavior>[m_blockBehaviorsByContents.Length];
            for (int i = 0; i < m_blockBehaviorsByContents.Length; i++) {
                foreach (string name in blockRegistry.Blocks[i].Properties.Interaction.Behaviors) {
                    AddBehavior(i, Project.FindSubsystem<SubsystemBlockBehavior>(name, true));
                }
            }
            m_blockBehaviors.Clear();
            foreach (SubsystemBlockBehavior behavior in Project.FindSubsystems<SubsystemBlockBehavior>()) {
                m_blockBehaviors.Add(behavior);
                foreach (int contents in behavior.HandledBlocks) {
                    AddBehavior(contents, behavior);
                }
            }
            for (int i = 0; i < m_blockBehaviorsByContents.Length; i++) {
                SubsystemBlockBehavior[] behaviors = byContents[i]?.ToArray() ?? [];
                m_blockBehaviorsByContents[i] = behaviors;
                m_useBehaviorsByContents[i] = Array.FindAll(behaviors, OverridesOnUse);
            }

            void AddBehavior(int contents, SubsystemBlockBehavior behavior) {
                List<SubsystemBlockBehavior> behaviors = byContents[contents] ??= [];
                if (!behaviors.Contains(behavior)) {
                    behaviors.Add(behavior);
                }
            }
        }

        static bool OverridesOnUse(SubsystemBlockBehavior behavior) {
            MethodInfo method = behavior.GetType().GetMethod(nameof(SubsystemBlockBehavior.OnUse), [typeof(Ray3), typeof(ComponentMiner)]);
            return method != null && method.DeclaringType != typeof(SubsystemBlockBehavior)
                && method.GetBaseDefinition().DeclaringType == typeof(SubsystemBlockBehavior);
        }
    }
}
