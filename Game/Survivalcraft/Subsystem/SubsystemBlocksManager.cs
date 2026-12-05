using System.Globalization;
using GameEntitySystem;
using TemplatesDatabase;
using static Game.BlocksManager;

namespace Game {
    [SubsystemTemplate("BlocksManager")]
    public class SubsystemBlocksManager : Subsystem {
        internal const string BlockIdsKey = "BlockIds";

        public ValuesDictionary m_savedValuesDictionary;

        internal Dictionary<int, string> SavedBlockIds { get; private set; }
        private IReadOnlyList<string> m_blockIds = [];

        public override void Initialize(Project project, ValuesDictionary valuesDictionary) {
            base.Initialize(project, valuesDictionary);
            SavedBlockIds = null;
            m_savedValuesDictionary = valuesDictionary;
            InitializeBlocks(this);
            PostProcessBlocksLoad();
            CraftingRecipesManager.Initialize();
        }

        public virtual void CallAllocate() {
            SavedBlockIds = m_savedValuesDictionary.TryGetValue(BlockIdsKey, out object savedIds) ? ReadBlockIds(savedIds) : null;
            if (SavedBlockIds == null && GameManager.IsNetworkProject) {
                throw new InvalidDataException("The host did not provide a block ID table.");
            }
        }

        internal static Dictionary<int, string> ReadBlockIds(object value) {
            if (value is not ValuesDictionary saved || saved.Count == 0) {
                throw new InvalidDataException("The world block ID table is empty or invalid.");
            }
            Dictionary<int, string> ids = [];
            HashSet<string> seen = new(StringComparer.Ordinal);
            foreach ((string key, object entry) in saved) {
                if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                    || index > Terrain.ContentsMask || entry is not string id || string.IsNullOrWhiteSpace(id)
                    || !seen.Add(id) || !ids.TryAdd(index, id)) {
                    throw new InvalidDataException($"Invalid world block mapping at '{key}'.");
                }
            }
            return ids;
        }

        internal void CaptureBlockIds(IReadOnlyList<string> resourceIds) => m_blockIds = resourceIds;

        internal static ValuesDictionary WriteBlockIds(IReadOnlyList<string> resourceIds) {
            ValuesDictionary ids = new();
            for (int index = 0; index < resourceIds.Count; index++) {
                if (resourceIds[index] is string id) {
                    ids.SetValue(index.ToString(CultureInfo.InvariantCulture), id);
                }
            }
            return ids;
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            ValuesDictionary ids = WriteBlockIds(m_blockIds);
            if (ids.Count > 0) {
                valuesDictionary.SetValue(BlockIdsKey, ids);
            }
        }
    }
}
