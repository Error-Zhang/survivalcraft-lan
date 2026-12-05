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
            List<SubsystemBlockBehavior>[] byContents = new List<SubsystemBlockBehavior>[m_blockBehaviorsByContents.Length];
            for (int i = 0; i < m_blockBehaviorsByContents.Length; i++) {
                foreach (string name in BlocksManager.Blocks[i].Properties.Interaction.Behaviors) {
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
                m_hasUseActionByContents[i] = behaviors.Any(OverridesOnUse);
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
