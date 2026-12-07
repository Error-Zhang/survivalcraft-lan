namespace Game {
    public class ChunkGenerationStep {
        public bool ShouldGenerate = true;
        public int GenerateOrder;
        public string Name;

        public bool ErrorLogged = false;

        public Action<TerrainColumn> GenerateAction;

        public ChunkGenerationStep(int generateOrder, Action<TerrainColumn> action) : this(
            generateOrder,
            action,
            action?.Method.Name
        ) { }

        public ChunkGenerationStep(int generateOrder, Action<TerrainColumn> action, string name) {
            ArgumentNullException.ThrowIfNull(action);
            GenerateOrder = generateOrder;
            GenerateAction = action;
            Name = name ?? action.Method.Name;
        }
    }
}
