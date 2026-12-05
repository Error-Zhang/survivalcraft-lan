using System.Reflection;
using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("BlockBehaviors")]
    public class SubsystemBlockBehaviors : Subsystem {
        public SubsystemBlockBehavior[][] m_blockBehaviorsByContents;

        public List<SubsystemBlockBehavior> m_blockBehaviors = [];

        SubsystemBlockBehavior[][] m_useBehaviorsByContents;

        public ReadOnlyList<SubsystemBlockBehavior> BlockBehaviors => new(m_blockBehaviors);

        public SubsystemBlockBehavior[] GetBlockBehaviors(int contents) => m_blockBehaviorsByContents[contents];

        public int GetUsePriority(int value, ComponentMiner miner) {
            int contents = Terrain.ExtractContents(value);
            foreach (SubsystemBlockBehavior behavior in m_useBehaviorsByContents[contents]) {
                if (behavior.CanUse(miner)) {
                    return BlockRegistry.Current.Blocks[contents].Properties.Interaction.PriorityUse;
                }
            }
            return 0;
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_blockBehaviorsByContents = new SubsystemBlockBehavior[BlockRegistry.Current.Blocks.Length][];
            m_useBehaviorsByContents = new SubsystemBlockBehavior[m_blockBehaviorsByContents.Length][];
            List<SubsystemBlockBehavior>[] byContents = new List<SubsystemBlockBehavior>[m_blockBehaviorsByContents.Length];
            for (int i = 0; i < m_blockBehaviorsByContents.Length; i++) {
                foreach (string name in BlockRegistry.Current.Blocks[i].Properties.Interaction.Behaviors) {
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
