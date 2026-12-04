using System.Reflection;
using System.Xml.Linq;
using Xunit;

namespace Survivalcraft.UnitTests;

public class EntityTemplateYamlTest {
    [Fact]
    public void PilotYamlTemplatesReproduceDatabaseSkeleton() {
        string directory = Path.Combine(AppContext.BaseDirectory, "CreatureResources");
        XElement database = XElement.Load(Path.Combine(directory, "Database.xml"));
        XElement before = new(database);
        string yaml = File.ReadAllText(Path.Combine(directory, "000-Templates.yml"));
        Type loader = typeof(Game.SubsystemCreatureSpawn).Assembly.GetType("Game.YamlEntityTemplates", true);
        MethodInfo apply = loader.GetMethod("Apply", BindingFlags.Static | BindingFlags.Public);
        apply.Invoke(null, [database, yaml, "Entities/000-Templates.yml"]);

        foreach (string name in before.Descendants("EntityTemplate").Select(item => (string)item.Attribute("Name"))) {
            XElement expected = before.Descendants("EntityTemplate").Single(item => (string)item.Attribute("Name") == name);
            XElement actual = database.Descendants("EntityTemplate").Single(item => (string)item.Attribute("Name") == name);
            if (!Equivalent(expected, actual)) {
                string differences = string.Join(
                    " | ",
                    expected.Elements("MemberComponentTemplate").Zip(actual.Elements("MemberComponentTemplate"))
                        .Where(pair => pair.First.ToString(SaveOptions.DisableFormatting) != pair.Second.ToString(SaveOptions.DisableFormatting))
                        .Select(pair => $"expected={pair.First}; actual={pair.Second}")
                );
                throw new Xunit.Sdk.XunitException($"Template '{name}' differs after YAML load. {differences}");
            }
        }
    }

    static bool Equivalent(XElement expected, XElement actual) =>
        expected.Name == actual.Name
        && expected.Attributes().Select(attribute => (attribute.Name, attribute.Value))
            .SequenceEqual(actual.Attributes().Select(attribute => (attribute.Name, attribute.Value)))
        && expected.Elements().Count() == actual.Elements().Count()
        && expected.Elements().Zip(actual.Elements()).All(pair => Equivalent(pair.First, pair.Second));

    [Fact]
    public void PilotYamlRejectsChangedIdentityAndMissingComponent() {
        string directory = Path.Combine(AppContext.BaseDirectory, "CreatureResources");
        string yaml = File.ReadAllText(Path.Combine(directory, "000-Templates.yml"));
        Type loader = typeof(Game.SubsystemCreatureSpawn).Assembly.GetType("Game.YamlEntityTemplates", true);
        MethodInfo apply = loader.GetMethod("Apply", BindingFlags.Static | BindingFlags.Public);

        XElement database = XElement.Load(Path.Combine(directory, "Database.xml"));
        string changedParent = yaml.Replace("    Inherit: Player", "    Inherit: MissingParent");
        TargetInvocationException error = Assert.Throws<TargetInvocationException>(() =>
            apply.Invoke(null, [database, changedParent, "Entities/000-Templates.yml"]));
        Assert.Contains("MissingParent", Assert.IsType<InvalidDataException>(error.InnerException).Message);

        database = XElement.Load(Path.Combine(directory, "Database.xml"));
        string missingComponent = yaml.Replace("      - Name: DiggingCracks", "      - Name: MissingComponent");
        error = Assert.Throws<TargetInvocationException>(() =>
            apply.Invoke(null, [database, missingComponent, "Entities/000-Templates.yml"]));
        Assert.Contains("MissingComponent", Assert.IsType<InvalidDataException>(error.InnerException).Message);
    }
}
