using System.Globalization;
using GameEntitySystem;
using TemplatesDatabase;
using static Game.BlocksManager;

namespace Game {
    public class SubsystemBlocksManager : Subsystem {
        internal const string BlockIdsKey = "BlockIds";

        public Dictionary<string, int> DynamicBlockNameToIndex = new(StringComparer.Ordinal);
        public ValuesDictionary m_savedValuesDictionary;

        internal Dictionary<int, string> SavedBlockIds { get; private set; }
        private readonly Dictionary<int, string> m_blockIds = [];

        public override void Initialize(Project project, ValuesDictionary valuesDictionary) {
            base.Initialize(project, valuesDictionary);
            DynamicBlockNameToIndex.Clear();
            SavedBlockIds = null;
            m_savedValuesDictionary = valuesDictionary;
            InitializeBlocks(this);
            PostProcessBlocksLoad();
            CraftingRecipesManager.Initialize();
        }

        public virtual void CallAllocate() {
            if (m_savedValuesDictionary.TryGetValue(BlockIdsKey, out object savedIds)) {
                SavedBlockIds = ReadBlockIds(savedIds);
                return;
            }
            foreach ((string key, object value) in m_savedValuesDictionary) {
                if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int index)) {
                    continue;
                }
                if (value is string { Length: 0 }) {
                    continue;
                }
                if (index <= SurvivalCraftBlockCount || index > Terrain.ContentsMask
                    || value is not string className || string.IsNullOrWhiteSpace(className)
                    || !DynamicBlockNameToIndex.TryAdd(className, index)) {
                    throw new InvalidDataException($"Invalid legacy block mapping at '{key}'.");
                }
            }
        }

        private static Dictionary<int, string> ReadBlockIds(object value) {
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

        internal void CaptureBlockIds(BlockAllocateData[] assignments) {
            DynamicBlockNameToIndex.Clear();
            m_blockIds.Clear();
            for (int index = 0; index < assignments.Length; index++) {
                if (assignments[index] is BlockAllocateData entry) {
                    m_blockIds.Add(index, entry.ResourceId);
                    if (index > SurvivalCraftBlockCount) {
                        DynamicBlockNameToIndex.Add(entry.Block.GetType().Name, index);
                    }
                }
            }
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            ValuesDictionary ids = new();
            foreach ((int index, string id) in m_blockIds) {
                ids.SetValue(index.ToString(CultureInfo.InvariantCulture), id);
            }
            if (ids.Count > 0) {
                valuesDictionary.SetValue(BlockIdsKey, ids);
            }
            foreach ((string name, int index) in DynamicBlockNameToIndex) {
                valuesDictionary.SetValue(index.ToString(CultureInfo.InvariantCulture), name);
            }
        }
    }
}
