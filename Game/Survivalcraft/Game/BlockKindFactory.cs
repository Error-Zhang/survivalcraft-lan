using System.Collections.Frozen;
using Engine;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal static class BlockKindFactory {
        static readonly FrozenDictionary<string, Func<Parameters, Block>> s_factories =
            new Dictionary<string, Func<Parameters, Block>>(StringComparer.Ordinal) {
                ["Cube"] = CreateCube,
                ["PaintedCube"] = p => new PaintedCubeBlock(-1, p.Optional("PaintStateVersion", 1)),
                ["Flat"] = _ => new FlatBlock(),
                ["Cross"] = _ => new CrossBlock(),
                ["Flower"] = _ => new FlowerBlock(),
                ["Wood"] = _ => new WoodBlock(),
                ["Stairs"] = _ => new StairsBlock(),
                ["Slab"] = CreateSlab,
                ["WireThrough"] = _ => new WireThroughBlock(),
                ["Tool"] = p => new ToolBlock(p.Required<string>("Model")),
                ["Spear"] = _ => new SpearBlock(),
                ["Furnace"] = _ => new FurnaceBlock(),
                ["Chunk"] = CreateChunk,
                ["Ingot"] = p => new IngotBlock(p.Required<string>("Mesh")),
                ["Food"] = CreateFood,
                ["Door"] = p => new DoorBlock(p.Required<string>("Model"), p.Required<float>("PivotDistance")),
                ["Trapdoor"] = p => new TrapdoorBlock(p.Required<string>("Model")),
                ["Ladder"] = p => new LadderBlock(p.Required<string>("Model"), p.Required<float>("Offset")),
                ["PostedSign"] = CreatePostedSign,
                ["AttachedSign"] = CreateAttachedSign,
                ["Fence"] = p => new FenceBlock(p.Required<string>("Model"), p.Optional("DoubleSided", false),
                    p.Optional("AlphaTest", false), -1, p.Optional("PostTint", Color.White), p.Optional("UnpaintedTint", Color.White)),
                ["FenceGate"] = p => new FenceGateBlock(p.Required<string>("Model"), p.Required<float>("PivotDistance"),
                    p.Optional("DoubleSided", false), p.Optional("AlphaTest", false), -1,
                    p.Optional("PostTint", Color.White), p.Optional("UnpaintedTint", Color.White)),
                ["Keg"] = p => new GunpowderKegBlock(p.Required<string>("Model"), p.Optional("Incendiary", false))
            }.ToFrozenDictionary(StringComparer.Ordinal);

        internal static Block Create(string kind, string id, string location, Dictionary<string, YamlNode> values,
            Func<YamlNode, Type, string, object> convert, out Action<Func<string, int>> resolveReferences) {
            if (!s_factories.TryGetValue(kind, out Func<Parameters, Block> factory)) {
                throw new InvalidDataException($"{location}: unknown block kind '{kind}'.");
            }
            Parameters parameters = new(kind, id, location, values, convert);
            Block block = factory(parameters);
            if (values.Count > 0) {
                throw new InvalidDataException($"{location}: unknown parameters for {kind}: {string.Join(", ", values.Keys)}.");
            }
            resolveReferences = parameters.ResolveReferences;
            return block;
        }

        static CubeBlock CreateCube(Parameters parameters) =>
            parameters.TryRead("PaintStateVersion", out int version)
                ? new CubeBlock { Painting = new CubePaint(version) }
                : new CubeBlock();

        static SlabBlock CreateSlab(Parameters parameters) {
            SlabBlock block = new(-1, -1);
            parameters.LinkBlock("FullBlock", index => block.m_fullBlockIndex = index);
            return block;
        }

        static FoodBlock CreateFood(Parameters parameters) {
            FoodBlock block = new(parameters.Required<string>("Model"), Matrix.Identity, parameters.Optional("Tint", Color.White), 0);
            string target = parameters.Required<string>("SpoilsInto");
            int data = parameters.Optional("SpoilsIntoData", 0);
            if (data < 0 || Terrain.ExtractData(Terrain.MakeBlockValue(BuiltInBlocks.Air, 0, data)) != data) {
                throw new InvalidDataException($"{parameters.Location}: SpoilsIntoData is outside the terrain format.");
            }
            parameters.LinkResource(target, index => block.m_rottenValue = Terrain.MakeBlockValue(index, 0, data));
            return block;
        }

        static PostedSignBlock CreatePostedSign(Parameters parameters) {
            PostedSignBlock block = new(parameters.Required<string>("Model"), -1, -1);
            parameters.LinkBlock("AttachedSign", index => block.m_attachedSignBlockIndex = index);
            return block;
        }

        static AttachedSignBlock CreateAttachedSign(Parameters parameters) {
            AttachedSignBlock block = new(parameters.Required<string>("Model"), -1, -1);
            parameters.LinkBlock("PostedSign", index => block.m_postedSignBlockIndex = index);
            return block;
        }

        static ChunkBlock CreateChunk(Parameters parameters) {
            Matrix transform = Matrix.CreateScale(parameters.Optional("Scale", 1f))
                * Matrix.CreateRotationX(parameters.Optional("RotationX", 0f))
                * Matrix.CreateRotationZ(parameters.Optional("RotationZ", 0f));
            Matrix textureTransform = Matrix.CreateScale(parameters.Optional("TextureScale", 1f));
            return new ChunkBlock(transform, textureTransform, parameters.Optional("Tint", Color.White), parameters.Optional("Smooth", false));
        }

        sealed class Parameters(string kind, string id, string location, Dictionary<string, YamlNode> values,
            Func<YamlNode, Type, string, object> convert) {
            public string Location => location;

            public Action<Func<string, int>> ResolveReferences { get; private set; }

            public T Required<T>(string name) => TryRead(name, out T value)
                ? value
                : throw new InvalidDataException($"{location}: {kind} requires Parameters.{name}.");

            public T Optional<T>(string name, T fallback) => TryRead(name, out T value) ? value : fallback;

            public bool TryRead<T>(string name, out T value) {
                if (!values.Remove(name, out YamlNode node)) {
                    value = default;
                    return false;
                }
                value = (T)convert(node, typeof(T), $"Parameters.{name}");
                return true;
            }

            public void LinkBlock(string name, Action<int> apply) => LinkResource(Required<string>(name), apply);

            public void LinkResource(string target, Action<int> apply) {
                ResolveReferences += indexOf => {
                    int index = indexOf(target == "self" ? id : target);
                    if (index < 0) {
                        throw new InvalidDataException($"{location}: unknown block ID '{target}'.");
                    }
                    apply(index);
                };
            }
        }
    }
}
