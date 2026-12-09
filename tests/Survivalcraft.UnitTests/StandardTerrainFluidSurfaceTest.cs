using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public class StandardTerrainFluidSurfaceTest {
    const int Water = 607;
    const int Magma = VoxelValue.MaximumBlockId;
    const int Stone = 130;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FluidSurfaceScanMatchesCellByCellReference(bool partialRange) {
        StandardTerrainGenerator generator = CreateGenerator();
        using TerrainColumn actual = CreateSubstrate();
        using TerrainColumn expected = CreateSubstrate();
        int bottomY = partialRange ? 23 : 0;
        int topY = partialRange ? 238 : TerrainColumn.Height;
        int[] carry = new int[TerrainColumn.Size * TerrainColumn.Size];
        int marked = MarkReference(expected, bottomY, topY, carry);

        if (partialRange) {
            int[] actualCarry = new int[carry.Length];
            CopyUpperBoundary(actual, topY, actualCarry);
            generator.UpdateFluidIsTop(actual, bottomY, topY, actualCarry);
            Assert.Equal(carry, actualCarry);
        }
        else {
            generator.UpdateFluidIsTop(actual);
        }

        Assert.True(marked > 0);
        Assert.Equal(Water, actual.GetCellContentsFast(0, 72, 0));
        Assert.True(FluidBlock.GetIsTop(Terrain.ExtractData(actual.GetCellValueFast(0, 72, 0))));
        Assert.False(FluidBlock.GetIsTop(Terrain.ExtractData(actual.GetCellValueFast(0, 71, 0))));
        Assert.Null(actual.GetStoredVoxelChunk(10));
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            Assert.Equal(expected.GetCellValueFast(index), actual.GetCellValueFast(index));
        }
    }

    static int MarkReference(TerrainColumn column, int bottomY, int topY, int[] carry) {
        CopyUpperBoundary(column, topY, carry);
        int marked = 0;
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                int shaft = z * TerrainColumn.Size + x;
                int above = carry[shaft];
                for (int y = topY - 1; y >= bottomY; y--) {
                    long value = column.GetCellValueFast(x, y, z);
                    int block = Terrain.ExtractContents(value);
                    if (block is Water or Magma && above is not (Water or Magma)) {
                        int data = FluidBlock.SetIsTop(Terrain.ExtractData(value), true);
                        column.SetCellValueFast(x, y, z, Terrain.MakeBlockValue(block, 0, data));
                        marked++;
                    }
                    above = block;
                }
                carry[shaft] = above;
            }
        }
        return marked;
    }

    static void CopyUpperBoundary(TerrainColumn column, int topY, int[] carry) {
        if (topY == TerrainColumn.Height) {
            return;
        }
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                carry[z * TerrainColumn.Size + x] = column.GetCellContentsFast(x, topY, z);
            }
        }
    }

    static TerrainColumn CreateSubstrate() {
        TerrainColumn column = new(null, -3, 2);
        column.WriteGeneratedSection(new VoxelChunk(new Point3(-3, 0, 2), new VoxelValue(Stone)));
        column.WriteGeneratedSection(new VoxelChunk(new Point3(-3, 3, 2), new VoxelValue(Magma, 9, 7)));
        column.WriteGeneratedSection(new VoxelChunk(new Point3(-3, 5, 2), new VoxelValue(0, 6)));
        column.WriteGeneratedSection(new VoxelChunk(new Point3(-3, 15, 2), new VoxelValue(Water, 11, 9)));
        foreach (int baseY in new[] { 16, 64, 224 }) {
            for (int z = 0; z < TerrainColumn.Size; z++) {
                for (int x = 0; x < TerrainColumn.Size; x++) {
                    for (int localY = 0; localY < VoxelChunk.Size; localY++) {
                        int block = ((localY / 3 + x + 2 * z) % 4) switch {
                            0 => Stone,
                            1 => Magma,
                            2 => Water,
                            _ => BuiltInBlocks.Air
                        };
                        column.SetCellValueFast(x, baseY + localY, z, Terrain.MakeBlockValue(block, 9, (1 << 17) | localY));
                    }
                }
            }
        }
        return column;
    }

    static StandardTerrainGenerator CreateGenerator() {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        BlockRegistrySnapshot registry = new(empty.Blocks,
            empty.FluidBlocks.SetItem(Water, new WaterBlock()).SetItem(Magma, new MagmaBlock()),
            FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex,
            FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex, empty.Categories, empty.Recipes, empty.BuiltIn);
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = TerrainGenerationMode.Continent;
        settings.TerrainRules.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        return new StandardTerrainGenerator(terrain);
    }
}
