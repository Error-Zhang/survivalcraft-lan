using Xunit;
using YamlDotNet.RepresentationModel;

namespace Survivalcraft.UnitTests;

public class CreatureResourceReferencesTest {
    [Fact]
    public void SpawnerEggsReferenceBuiltInEntityTemplates() {
        string directory = Path.Combine(AppContext.BaseDirectory, "CreatureResources");
        var database = YamlGameDatabaseTest.BuildBuiltInDatabase();
        var templates = database.Root.GetExplicitNestingChildren(database.FindDatabaseObjectType("EntityTemplate", true), true)
            .Select(template => template.Name)
            .ToHashSet(StringComparer.Ordinal);

        using StreamReader eggReader = File.OpenText(Path.Combine(directory, "110-Spawner Eggs.yml"));
        YamlStream yaml = new();
        yaml.Load(eggReader);
        YamlMappingNode blocks = Assert.IsType<YamlMappingNode>(Assert.Single(yaml.Documents).RootNode);
        YamlMappingNode egg = Assert.IsType<YamlMappingNode>(blocks.Children[new YamlScalarNode("egg")]);
        YamlSequenceNode eggs = Assert.IsType<YamlSequenceNode>(egg.Children[new YamlScalarNode("EggTypes")]);
        Assert.NotEmpty(eggs.Children);
        foreach (YamlNode entry in eggs.Children) {
            YamlMappingNode fields = Assert.IsType<YamlMappingNode>(entry);
            string creature = Assert.IsType<YamlScalarNode>(fields.Children[new YamlScalarNode("Creature")]).Value;
            Assert.True(templates.Contains(creature), $"Spawner egg references missing template '{creature}'.");
        }
    }
}
