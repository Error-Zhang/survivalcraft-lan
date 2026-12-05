using System.Collections.Immutable;
using Engine.Graphics;

namespace Game {
    public interface IBlockModelProvider {
        BlockModelReference BlockModel { get; }
    }

    public readonly record struct BlockModelReference(string Asset, ImmutableArray<string> RequiredMeshes) {
        public Model Load() => ContentManager.Get<Model>(Asset);
    }
}
