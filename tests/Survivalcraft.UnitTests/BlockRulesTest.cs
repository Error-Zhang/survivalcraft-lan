using System.Reflection;
using Game;
using GameEntitySystem;
using Xunit;
using YamlDotNet.RepresentationModel;

namespace Survivalcraft.UnitTests;

public class BlockRulesTest {
    static readonly Assembly s_game = typeof(Block).Assembly;
    static readonly Type s_definition = s_game.GetType("Game.YamlBlockDefinition", throwOnError: true)!;
    static readonly Lazy<IReadOnlyDictionary<string, Type>> s_subsystemMounts = new(() =>
        (IReadOnlyDictionary<string, Type>)s_definition.GetMethod("GetSubsystemMountTypes", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [new GameDatabase(YamlGameDatabaseTest.BuildBuiltInDatabase())])!);

    [Fact]
    public void ConfiguredDropsUseTheSameTableForQuantitiesDebrisAndState() {
        const int blockIndex = 40;
        const int otherIndex = 41;
        StateDropBlock block = new();
        ApplyDefinition(block, "Mining: {RequiredToolLevel: 2}");
        ApplyDrops(block, blockIndex, otherIndex, """
            Items:
              - Block: self
                Count: [2, 2]
              - Block: other
                Count: 3
                Data: 5
            Debris: false
            """);

        List<BlockDropValue> drops = [];
        int oldValue = Terrain.MakeBlockValue(blockIndex, 0, 9);
        block.GetDropValues(null, oldValue, BuiltInBlocks.Air, 1, drops, out bool showDebris);
        Assert.Empty(drops);
        Assert.False(showDebris);

        block.GetDropValues(null, oldValue, BuiltInBlocks.Air, 2, drops, out showDebris);
        Assert.False(showDebris);
        Assert.Equal([blockIndex, blockIndex, Terrain.MakeBlockValue(otherIndex, 0, 5), Terrain.MakeBlockValue(otherIndex, 0, 5),
            Terrain.MakeBlockValue(otherIndex, 0, 5)], drops.Select(drop => drop.Value));
        Assert.All(drops, drop => Assert.Equal(1, drop.Count));

        drops.Clear();
        Assert.False(block.RollStateDrops(drops, Terrain.ExtractData(oldValue)));
        Assert.Collection(drops,
            drop => Assert.Equal((oldValue, 2), (drop.Value, drop.Count)),
            drop => Assert.Equal((Terrain.MakeBlockValue(otherIndex, 0, 5), 3), (drop.Value, drop.Count)));
    }

    [Fact]
    public void DropExperiencePreviewWeightsAlternativesAndRespectsPaint() {
        const int blockIndex = 40;
        PaintedCubeBlock block = new(-1);
        ApplyDrops(block, blockIndex, 41, """
            Alternatives:
              - Chance: 0.25
                Experience: 4
              - Chance: 0.50
                Experience: 2
              - Items: []
            """);

        int unpaintedValue = Terrain.MakeBlockValue(blockIndex);
        int paintedValue = Terrain.MakeBlockValue(blockIndex, 0, PaintedCubeBlock.SetColor(0, 3));
        Assert.Equal(2d, GetExpectedExperience(block, unpaintedValue));
        Assert.Equal(0d, GetExpectedExperience(block, paintedValue));

        static double GetExpectedExperience(Block block, int value) => (double)typeof(Block)
            .GetMethod("GetExpectedDropExperience", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(block, [value])!;
    }

    [Theory]
    [InlineData(typeof(CubeBlock), 4, 0xFFF)]
    [InlineData(typeof(BowBlock), 8, 0xFF)]
    [InlineData(typeof(CrossbowBlock), 8, 0xFF)]
    [InlineData(typeof(MusketBlock), 8, 0xFF)]
    [InlineData(typeof(ClothingBlock), 8, 0xF)]
    [InlineData(typeof(PumpkinBlock), 4, 1)]
    [InlineData(typeof(EggBlock), 16, 1)]
    public void DamageUsesTheDeclaredBitsAndPreservesOtherCellData(Type blockType, int shift, int mask) {
        Block block = (Block)Activator.CreateInstance(blockType)!;
        const int contents = 42;
        const int light = 5;
        int damageMask = mask << shift;
        int otherData = 0x1FFFF & ~damageMask;
        int value = Terrain.MakeBlockValue(contents, light, otherData);

        int damaged = block.SetDamage(value, mask + 1);
        Assert.Equal(mask, block.GetDamage(damaged));
        Assert.Equal(otherData, Terrain.ExtractData(damaged) & ~damageMask);
        Assert.Equal(contents, Terrain.ExtractContents(damaged));
        Assert.Equal(light, Terrain.ExtractLight(damaged));
        Assert.Equal(value, block.SetDamage(damaged, -1));
    }

    [Theory]
    [InlineData(typeof(CubeBlock), 4095)]
    [InlineData(typeof(CrossbowBlock), 255)]
    [InlineData(typeof(ClothingBlock), 15)]
    [InlineData(typeof(EggBlock), 1)]
    public void YamlRejectsDurabilityThatCannotFitInTheBlocksDamageField(Type blockType, int maximum) {
        Block block = (Block)Activator.CreateInstance(blockType)!;
        ApplyDefinition(block, $"Tool: {{Durability: {maximum}}}");
        TargetInvocationException error = Assert.Throws<TargetInvocationException>(() =>
            ApplyDefinition(block, $"Tool: {{Durability: {maximum + 1}}}"));
        InvalidDataException invalidConfig = Assert.IsType<InvalidDataException>(error.InnerException);
        Assert.Contains("blocks.yml/test_block", invalidConfig.Message);
        Assert.Contains($"Tool.Durability {maximum + 1} must be between -1 and {maximum}", invalidConfig.Message);
        Assert.Equal(maximum, block.Properties.Tool.Durability);
    }

    [Fact]
    public void BehaviorListKeepsDeclarationOrderAndResolvesMountAliases() {
        Block block = new CubeBlock();
        ApplyDefinition(block, "Interaction: {Behaviors: [RotBlockBehavior, BucketBlockBehavior, DoorBehavior]}", s_subsystemMounts.Value);
        Assert.Equal(new[] { "RotBlockBehavior", "BucketBlockBehavior", "DoorBehavior" }, block.Properties.Interaction.Behaviors.ToArray());

        ApplyDefinition(block, "Interaction: {Behaviors: []}", s_subsystemMounts.Value);
        Assert.Empty(block.Properties.Interaction.Behaviors);
    }

    [Theory]
    [InlineData("[BucketBehaviorTypo]", "unknown subsystem mount 'BucketBehaviorTypo'")]
    [InlineData("[BedrockBlockBehavior]", "unknown subsystem mount 'BedrockBlockBehavior'")]
    [InlineData("[Audio]", "'Audio', which must be a SubsystemBlockBehavior")]
    [InlineData("[BucketBlockBehavior, BucketBlockBehavior]", "duplicate behavior 'BucketBlockBehavior'")]
    [InlineData("BucketBlockBehavior", "must be a list of subsystem mount names")]
    [InlineData("['']", "requires a nonempty subsystem mount name")]
    public void InvalidBehaviorListReportsItsSourceBlockAndBehavior(string yaml, string diagnosis) {
        Block block = new CubeBlock();
        TargetInvocationException wrapped = Assert.Throws<TargetInvocationException>(() =>
            ApplyDefinition(block, $"Interaction: {{Behaviors: {yaml}}}", s_subsystemMounts.Value));
        InvalidDataException error = Assert.IsType<InvalidDataException>(wrapped.InnerException);
        Assert.Contains("blocks.yml/test_block", error.Message);
        Assert.Contains("Interaction.Behaviors", error.Message);
        Assert.Contains(diagnosis, error.Message);
    }

    static void ApplyDefinition(Block block, string sections, IReadOnlyDictionary<string, Type> subsystemMounts = null) {
        System.Collections.IEnumerable definitions = (System.Collections.IEnumerable)s_definition.GetMethod("Read")!
            .Invoke(null, [$"test_block: {{{sections}}}", "blocks.yml", "Tools", 1])!;
        object definition = definitions.Cast<object>().Single();
        s_definition.GetMethod("Apply")!.Invoke(definition,
            [block, new[] { "Tools" }, CreateLoader("YamlCraftingRecipes"), CreateLoader("YamlBlockDrops"), CreateLoader("YamlEggTypes"),
                subsystemMounts ?? new Dictionary<string, Type>()]);
    }

    static void ApplyDrops(Block block, int blockIndex, int otherIndex, string definition) {
        YamlStream yaml = new();
        yaml.Load(new StringReader(definition));
        object loader = CreateLoader("YamlBlockDrops");
        Type loaderType = loader.GetType();
        Block other = new CubeBlock();
        PropertyInfo index = typeof(Block).GetProperty(nameof(Block.BlockIndex))!;
        index.SetValue(block, blockIndex);
        index.SetValue(other, otherIndex);
        loaderType.GetMethod("Add")!.Invoke(loader, ["test_block", block, yaml.Documents[0].RootNode, "drops.yml"]);
        loaderType.GetMethod("Add")!.Invoke(loader, ["other", other, null, "drops.yml"]);
        loaderType.GetMethod("Apply")!.Invoke(loader, null);
    }

    static object CreateLoader(string name) => Activator.CreateInstance(s_game.GetType("Game." + name, throwOnError: true)!)!;

    sealed class StateDropBlock : CubeBlock {
        public bool RollStateDrops(List<BlockDropValue> drops, int data) => AddStateDrops(drops, data);
    }
}
