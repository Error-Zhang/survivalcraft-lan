using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Reflection;
using Game;
using GameEntitySystem;

namespace Survivalcraft.UnitTests;

internal sealed class BlockRegistryFixture : IDisposable {
    static readonly FieldInfo s_current = typeof(BlockRegistry).GetField("m_current", BindingFlags.NonPublic | BindingFlags.Static)!;
    readonly BlockRegistrySnapshot m_previous = BlockRegistry.Current;

    BlockRegistryFixture(BlockRegistrySnapshot snapshot) => s_current.SetValue(null, snapshot);

    public static BlockRegistryFixture Install(BlockRegistrySnapshot snapshot) => new(snapshot);

    public static BlockRegistryFixture Install(params (int Index, Block Block)[] entries) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        if (entries.Length == 0) {
            return new(empty);
        }

        Block[] blocks = new Block[Terrain.ContentsMask + 1];
        FluidBlock[] fluids = new FluidBlock[blocks.Length];
        foreach ((int index, Block block) in entries) {
            blocks[index] = block;
            fluids[index] = block as FluidBlock;
        }
        return new(new BlockRegistrySnapshot(
            ImmutableArray.Create(blocks),
            ImmutableArray.Create(fluids),
            FrozenDictionary<string, int>.Empty,
            FrozenDictionary<Type, int>.Empty,
            empty.BlockTypeToOriginalIndex,
            FrozenDictionary<string, int>.Empty,
            empty.BlockIdsByIndex,
            empty.Categories,
            empty.Recipes,
            empty.BuiltIn
        ));
    }

    public void Dispose() => s_current.SetValue(null, m_previous);

    internal sealed class TestProject : Project {
        public override object RuntimeServices { get; }

        internal TestProject(BlockRegistrySnapshot registry) {
            GameRuntimeServices services = GameRuntimeServices.CreateForProject(this);
            services.CaptureBlockRegistry(registry);
            RuntimeServices = services;
        }
    }
}
