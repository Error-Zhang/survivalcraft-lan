using System.Reflection;
using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("BlockBehaviors")]
    public class SubsystemBlockBehaviors : Subsystem {
        public SubsystemBlockBehavior[][] m_blockBehaviorsByContents;

        public List<SubsystemBlockBehavior> m_blockBehaviors = [];

        bool[] m_hasUseActionByContents;

        public ReadOnlyList<SubsystemBlockBehavior> BlockBehaviors => new(m_blockBehaviors);

        public SubsystemBlockBehavior[] GetBlockBehaviors(int contents) => m_blockBehaviorsByContents[contents];

        internal bool HasUseAction(int contents) => m_hasUseActionByContents?[contents] == true;

        public override void Load(ValuesDictionary valuesDictionary) {
            m_blockBehaviorsByContents = new SubsystemBlockBehavior[BlocksManager.Blocks.Length][];
            m_hasUseActionByContents = new bool[m_blockBehaviorsByContents.Length];
            Dictionary<int, HashSet<SubsystemBlockBehavior>> dictionary = [];
            for (int i = 0; i < m_blockBehaviorsByContents.Length; i++) {
                dictionary[i] = [];
                string[] array = BlocksManager.Blocks[i].Properties.Interaction.Behaviors.Split(',', StringSplitOptions.RemoveEmptyEntries);
                foreach (string text in array) {
                    SubsystemBlockBehavior item = Project.FindSubsystem<SubsystemBlockBehavior>(text.Trim(), true);
                    dictionary[i].Add(item);
                }
            }
            foreach (SubsystemBlockBehavior item2 in Project.FindSubsystems<SubsystemBlockBehavior>()) {
                m_blockBehaviors.Add(item2);
                int[] handledBlocks = item2.HandledBlocks;
                foreach (int key in handledBlocks) {
                    dictionary[key].Add(item2);
                }
            }
            for (int k = 0; k < m_blockBehaviorsByContents.Length; k++) {
                SubsystemBlockBehavior[] behaviors = dictionary[k].ToArray();
                m_blockBehaviorsByContents[k] = behaviors;
                m_hasUseActionByContents[k] = behaviors.Any(OverridesOnUse);
            }
        }

        static bool OverridesOnUse(SubsystemBlockBehavior behavior) {
            MethodInfo method = behavior.GetType().GetMethod(nameof(SubsystemBlockBehavior.OnUse), [typeof(Ray3), typeof(ComponentMiner)]);
            return method != null && method.DeclaringType != typeof(SubsystemBlockBehavior)
                && method.GetBaseDefinition().DeclaringType == typeof(SubsystemBlockBehavior);
        }
    }
}
