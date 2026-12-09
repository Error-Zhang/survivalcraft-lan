using System.Reflection;
using Engine;
using Game;
using GameEntitySystem;
using Survivalcraft.Simulation.Food;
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
    public void DeferredInteractionKeepsOnlyTheCurrentTarget() {
        ComponentMiner miner = new();
        miner.SetRequiresPending(ComponentMiner.PendingAction.Interact);
        TerrainRaycastResult terrain = new() { Value = Terrain.MakeBlockValue(42) };
        MovingBlocksRaycastResult moving = new() { MovingBlock = new MovingBlock { Value = Terrain.MakeBlockValue(43) } };

        Assert.False(miner.Interact(terrain));
        Assert.False(miner.Interact(moving));
        Assert.Equal(terrain.Value, miner.InteractPendingValue);

        miner.ClearIsPending(ComponentMiner.PendingAction.Interact);
        Assert.False(miner.Interact(moving));
        Assert.Equal(moving.MovingBlock.Value, miner.InteractPendingValue);

        miner.ClearAllIsPending();
        Assert.False(miner.Interact(terrain));
        Assert.Equal(terrain.Value, miner.InteractPendingValue);
    }

    [Fact]
    public void FoodUsesYamlDefaultsAndAppliesPumpkinState() {
        const string food = "Food: {Tags: fruit, Energy: 0.25, Satiety: 0.25, Nutrition: 0.25, SpoilRate: 0.083333}";
        Block cube = new CubeBlock();
        Block pumpkin = new PumpkinBlock();
        ApplyDefinition(cube, food);
        ApplyDefinition(pumpkin, food);

        long young = Terrain.MakeBlockValue(1, 0, BasePumpkinBlock.SetSize(0, 3));
        long ripe = Terrain.MakeBlockValue(1, 0, BasePumpkinBlock.SetIsDead(BasePumpkinBlock.SetSize(0, 7), true));
        FoodDefinition cubeFood = FoodDefinitionProvider.Get(cube, young);
        FoodDefinition youngPumpkinFood = FoodDefinitionProvider.Get(pumpkin, young);
        FoodDefinition ripePumpkinFood = FoodDefinitionProvider.Get(pumpkin, ripe);
        Assert.Equal(0.25f, cubeFood.Values.Energy, 3);
        Assert.Equal(0.25f, cubeFood.Values.Nutrition, 3);
        Assert.Equal(0.25f, cubeFood.Values.Satiety, 3);
        Assert.Equal(0.083333f, cubeFood.Values.SpoilRate, 3);
        Assert.Contains("fruit", cubeFood.Tags);
        Assert.Equal(0f, youngPumpkinFood.Values.Energy);
        Assert.Equal(0f, youngPumpkinFood.Values.SpoilRate);
        Assert.Equal(0.25f, ripePumpkinFood.Values.Energy, 3);
        Assert.Equal(0.083333f, ripePumpkinFood.Values.SpoilRate, 3);
    }

    [Fact]
    public void OmittedYamlFieldsUseBlockDefaults() {
        Block block = new CubeBlock();
        ApplyDefinition(block, "Catalog: {Order: 4}");

        Assert.Equal(1f, block.Properties.Appearance.FirstPersonScale);
        Assert.True(block.Properties.Interaction.IsPlaceable);
        Assert.True(block.Properties.Physics.IsCollidable);
        Assert.True(block.Properties.Physics.IsFluidBlocker);
        Assert.Null(block.Properties.Interaction.DefaultIsNonAttachable);
        Assert.Equal(BlockDigMethod.None, block.Properties.Mining.DigMethod);
        Assert.Equal(40, block.Properties.Item.MaxStacking);
        Assert.Equal(-1, block.Properties.Tool.Durability);
        Assert.Equal(1f, block.Properties.Combat.DefaultProjectilePower);

        Block configured = new CubeBlock();
        ApplyDefinition(configured, "Interaction: {DefaultIsNonAttachable: false}, Mining: {DigMethod: Shovel}, Combat: {ProjectileSpeed: 0}");

        Assert.False(configured.Properties.Interaction.DefaultIsNonAttachable);
        Assert.Equal(BlockDigMethod.Shovel, configured.Properties.Mining.DigMethod);
        Assert.Equal(0f, configured.Properties.Combat.ProjectileSpeed);
    }

    [Fact]
    public void RaycastUsesTheRequestedBoxesAndHandlesEmptyShapes() {
        Block block = new InteractionOnlyBlock();
        Ray3 ray = new(new Vector3(-1, 0.5f, 0.5f), Vector3.UnitX);

        Assert.Null(BlockCollision.Raycast(block, ray, null, BuiltInBlocks.Air, false, out _, out _));
        float? distance = BlockCollision.Raycast(block, ray, null, BuiltInBlocks.Air, true, out int boxIndex, out BoundingBox box);
        Assert.Equal(1f, distance);
        Assert.Equal(1, boxIndex);
        Assert.Equal(Vector3.Zero, box.Min);
    }

    [Fact]
    public void ConfiguredDropsUseTheSameTableForQuantitiesDebrisAndState() {
        const int blockIndex = 40;
        const int otherIndex = 41;
        CubeBlock block = new();
        SubsystemTerrain terrain = new();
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
        long oldValue = Terrain.MakeBlockValue(blockIndex, 0, 9);
        block.GetDropValues(terrain, oldValue, BuiltInBlocks.Air, 1, drops, out bool showDebris);
        Assert.Empty(drops);
        Assert.False(showDebris);

        block.GetDropValues(terrain, oldValue, BuiltInBlocks.Air, 2, drops, out showDebris);
        Assert.False(showDebris);
        Assert.Equal([blockIndex, blockIndex, Terrain.MakeBlockValue(otherIndex, 0, 5), Terrain.MakeBlockValue(otherIndex, 0, 5),
            Terrain.MakeBlockValue(otherIndex, 0, 5)], drops.Select(drop => drop.Value));
        Assert.All(drops, drop => Assert.Equal(1, drop.Count));

        drops.Clear();
        Assert.False(block.Drops.AddStateDrops(terrain.RuntimeServices.BlockRegistry, block.Random, drops, Terrain.ExtractData(oldValue)));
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

        long unpaintedValue = Terrain.MakeBlockValue(blockIndex);
        long paintedValue = Terrain.MakeBlockValue(blockIndex, 0, PaintedCubeBlock.SetColor(0, 3));
        Assert.Equal(2d, GetExpectedExperience(block, unpaintedValue));
        Assert.Equal(0d, GetExpectedExperience(block, paintedValue));

        static double GetExpectedExperience(Block block, long value) => (double)typeof(Block)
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
        const int contents = 4042;
        const int light = 5;
        int damageMask = mask << shift;
        int otherData = 0x3FFFF & ~damageMask;
        long value = Terrain.MakeBlockValue(contents, light, otherData);

        long damaged = block.SetDamage(value, mask + 1);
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

    [Fact]
    public void ObsoleteBlockIdAliasesAreRejected() {
        TargetInvocationException wrapped = Assert.Throws<TargetInvocationException>(() =>
            ApplyDefinition(new CubeBlock(), "FormerIds: [old_block]"));
        InvalidDataException error = Assert.IsType<InvalidDataException>(wrapped.InnerException);
        Assert.Contains("unknown block section 'FormerIds'", error.Message);
    }

    static void ApplyDefinition(Block block, string sections, IReadOnlyDictionary<string, Type> subsystemMounts = null) {
        System.Collections.IEnumerable definitions = (System.Collections.IEnumerable)s_definition.GetMethod("Read")!
            .Invoke(null, [$"test_block: {{{sections}}}", "blocks.yml", "Tools", 1])!;
        object definition = definitions.Cast<object>().Single();
        s_definition.GetMethod("Apply")!.Invoke(definition,
            [block, new[] { "Tools" }, CreateLoader("YamlCraftingRecipes"), CreateLoader("YamlBlockDrops", (Func<string, int>)(_ => -1)), CreateLoader("YamlEggTypes"),
                subsystemMounts ?? new Dictionary<string, Type>()]);
    }

    static void ApplyDrops(Block block, int blockIndex, int otherIndex, string definition) {
        YamlStream yaml = new();
        yaml.Load(new StringReader(definition));
        object loader = CreateLoader("YamlBlockDrops", (Func<string, int>)(id => id == "other" ? otherIndex : -1));
        Type loaderType = loader.GetType();
        PropertyInfo index = typeof(Block).GetProperty(nameof(Block.BlockIndex))!;
        index.SetValue(block, blockIndex);
        loaderType.GetMethod("Add")!.Invoke(loader, [block, yaml.Documents[0].RootNode, "drops.yml"]);
        loaderType.GetMethod("Apply")!.Invoke(loader, null);
    }

    static object CreateLoader(string name, params object[] args) => Activator.CreateInstance(s_game.GetType("Game." + name, throwOnError: true)!, args)!;

    sealed class InteractionOnlyBlock : CubeBlock {
        public override BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, long value) => [];

        public override BoundingBox[] GetCustomInteractionBoxes(SubsystemTerrain terrain, long value) =>
            [new(Vector3.UnitX, new Vector3(2, 1, 1)), new(Vector3.Zero, Vector3.One)];
    }
}
