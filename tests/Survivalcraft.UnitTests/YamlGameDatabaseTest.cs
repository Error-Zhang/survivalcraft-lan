using System.Reflection;
using System.Xml.Linq;
using Game;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public class YamlGameDatabaseTest {
    static readonly Type LoaderType = typeof(EntityResourceManager).Assembly.GetType("Game.YamlGameDatabase", true);
    static readonly MethodInfo AddFile = LoaderType.GetMethod("AddFile");
    static readonly MethodInfo Build = LoaderType.GetMethod("Build");

    [Fact]
    public void DatabaseLoadsHistoricalTemplateIdentitiesAndPlayerOverrides() {
        XElement node = BuildBuiltInDatabase();
        GameDatabase database = new(XmlDatabaseSerializer.LoadDatabase(node)) {
            ApplyEntityTemplateDefaults = EntityResourceManager.ApplyOverrides
        };
        XElement malePlayer = node.Descendants("EntityTemplate").Single(template => (string)template.Attribute("Name") == "MalePlayer");
        Assert.Null(malePlayer.Elements("MemberComponentTemplate").Single(member => (string)member.Attribute("Name") == "Player")
            .Attribute("InheritanceParent"));
        Assert.Equal(83, node.Descendants("EntityTemplate").Count());
        Assert.Equal(735, node.Descendants("MemberComponentTemplate").Count());
        Assert.Equal(90, node.Descendants("ComponentTemplate").Count());
        Assert.Equal(115, node.Descendants("SubsystemTemplate").Count());
        Assert.Equal(2, node.Descendants("ProjectTemplate").Count());

        DatabaseObject player = database.Database.FindDatabaseObject(
            new Guid("bef1b918-6418-41c9-a598-95e8ffd39ab3"), database.EntityTemplateType, true);
        Assert.Equal("MalePlayer", player.Name);

        string playersFile = Path.Combine(ResourcesPath, "Entities", "050-Players and Special.yml");
        try {
            EntityResourceManager.Load(File.ReadAllText(playersFile), playersFile);
            EntityData oldSave = new(database, XElement.Parse("""
                <Entity Id="1" Guid="bef1b918-6418-41c9-a598-95e8ffd39ab3" Name="MalePlayer" />
                """));
            ValuesDictionary playerValues = oldSave.ValuesDictionary.GetValue<ValuesDictionary>("Player");
            Assert.Equal(CreatureCategory.LandOther, playerValues.GetValue<CreatureCategory>("Category"));
            Assert.Equal("Game.ComponentPlayer", playerValues.GetValue<string>("Class"));
        }
        finally {
            EntityResourceManager.BeginLoad("");
        }
    }

    [Fact]
    public void ComponentOverridesReuseInheritedMembersAndCanSelectAnotherTemplate() {
        const string entities = """
            Creatures:
              Variant:
                Inherit: Base
                Components:
                  Body:
                    Mass: 350
                  Feed:
                    Use: ManualFeed
                    Enabled: false
              Base:
                Components:
                  Body: _
                  Feed: AutoFeed
            """;
        object loader = Activator.CreateInstance(LoaderType, "");
        AddFile.Invoke(loader, ["components.yml", """
            Components:
              Component: {}
              Body:
                Mass: 10.0
              AutoFeed:
                Enabled: true
              ManualFeed:
                Enabled: true
            """, "Components"]);
        AddFile.Invoke(loader, ["entities.yml", entities, "Creatures"]);

        XElement node = (XElement)Build.Invoke(loader, null);
        XElement variantNode = node.Descendants("EntityTemplate").Single(template => (string)template.Attribute("Name") == "Variant");
        Assert.Equal("Feed", (string)Assert.Single(variantNode.Elements("MemberComponentTemplate")).Attribute("Name"));
        try {
            EntityResourceManager.Load(entities, "entities.yml");
            GameDatabase database = new(XmlDatabaseSerializer.LoadDatabase(node)) {
                ApplyEntityTemplateDefaults = EntityResourceManager.ApplyOverrides
            };
            DatabaseObject variant = database.Database.FindDatabaseObject("Variant", database.EntityTemplateType, true);
            ValuesDictionary values = database.CreateEntityTemplateValues(variant);
            Assert.Equal(350f, values.GetValue<ValuesDictionary>("Body").GetValue<float>("Mass"));
            ValuesDictionary feed = values.GetValue<ValuesDictionary>("Feed");
            Assert.Equal("ManualFeed", feed.DatabaseObject.ExplicitInheritanceParent.Name);
            Assert.False(feed.GetValue<bool>("Enabled"));
            Assert.False(feed.ContainsKey("Use"));
        }
        finally {
            EntityResourceManager.BeginLoad("");
        }
    }

    [Fact]
    public void LegacyXdbCanPatchParameterFromYaml() {
        XElement database = BuildBuiltInDatabase();
        using MemoryStream patch = new(System.Text.Encoding.UTF8.GetBytes("""
            <Database>
              <Parameter Guid="2f640b28-1d73-4add-9f2c-f73d869666f4" New-Value="12" />
            </Database>
            """));
        ModsManager.CombineDataBase(database, patch);

        GameDatabase runtime = new(XmlDatabaseSerializer.LoadDatabase(database));
        DatabaseObject body = runtime.Database.FindDatabaseObject("Body", runtime.ComponentTemplateType, true);
        ValuesDictionary parameters = new();
        parameters.PopulateFromDatabaseObject(body);
        Assert.Equal(12f, parameters.GetValue<float>("Mass"));
    }

    [Fact]
    public void UnknownMountReportsItsSource() {
        object loader = Activator.CreateInstance(LoaderType, "");
        AddFile.Invoke(loader, ["sample.yml", """
            Creatures:
              Sample:
                Components:
                  MissingComponent: _
            """, "Creatures"]);
        TargetInvocationException error = Assert.Throws<TargetInvocationException>(() => Build.Invoke(loader, null));
        Assert.Contains("sample.yml/Sample/Components/MissingComponent", Assert.IsType<InvalidDataException>(error.InnerException).Message);
        Assert.Contains("MissingComponent", error.InnerException.Message);
    }

    static string ResourcesPath => Path.Combine(AppContext.BaseDirectory, "CreatureResources");

    internal static XElement BuildBuiltInDatabase() {
        object loader = Activator.CreateInstance(LoaderType, File.ReadAllText(Path.Combine(ResourcesPath, "LegacyIds.txt")));
        foreach ((string directory, string section) in new[] {
            ("Components", "Components"), ("Subsystems", "Subsystems"), ("Projects", "Projects"), ("Entities", "Creatures")
        }) {
            foreach (string path in Directory.GetFiles(Path.Combine(ResourcesPath, directory), "*.yml").Order(StringComparer.Ordinal)) {
                AddFile.Invoke(loader, [path, File.ReadAllText(path), section]);
            }
        }
        return (XElement)Build.Invoke(loader, null);
    }
}
