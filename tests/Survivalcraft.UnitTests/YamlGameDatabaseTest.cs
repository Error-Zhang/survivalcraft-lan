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
    public void DatabaseLoadsNamedTemplatesAndRoundTripsPlayer() {
        GameDatabase database = new(BuildBuiltInDatabase()) {
            ApplyEntityTemplateDefaults = EntityResourceManager.ApplyOverrides
        };
        DatabaseObject root = database.Database.Root;
        Assert.Equal(83, root.GetExplicitNestingChildren(database.EntityTemplateType, true).Count());
        Assert.Equal(91, root.GetExplicitNestingChildren(database.ComponentTemplateType, true).Count());
        Assert.Equal(115, root.GetExplicitNestingChildren(database.SubsystemTemplateType, true).Count());
        DatabaseObject project = Assert.Single(root.GetExplicitNestingChildren(database.ProjectTemplateType, true));
        Assert.Equal(WorldsManager.WorldProjectTemplateName, project.Name);
        ValuesDictionary projectValues = new();
        projectValues.PopulateFromDatabaseObject(project);
        Assert.Equal(new[] { "GameInfo", "Terrain" },
            projectValues.GetValue<ValuesDictionary>("Players").GetValue<string[]>("Dependencies"));
        ValuesDictionary sign = projectValues.GetValue<ValuesDictionary>("SignBlockBehavior");
        Assert.Equal(new[] { "MovingBlocks" }, sign.GetValue<string[]>("Dependencies"));
        Assert.Equal(typeof(SubsystemSignBlockBehavior).FullName, sign.GetValue<string>("Class"));
        Assert.Equal("BlockBehavior", sign.DatabaseObject.ExplicitInheritanceParent.ExplicitInheritanceParent.Name);
        Assert.Equal("FluidBlockBehavior", projectValues.GetValue<ValuesDictionary>("EntityBlockBehavior")
            .DatabaseObject.ExplicitInheritanceParent.ExplicitInheritanceParent.Name);

        string playersFile = Path.Combine(ResourcesPath, "Entities", "050-Players and Special.yml");
        try {
            EntityResourceManager.Load(File.ReadAllText(playersFile), playersFile);
            EntityData player = new(database, XElement.Parse("""<Entity Id="1" Name="MalePlayer" />"""));
            XElement save = new("Entity");
            player.Save(save);
            Assert.Equal("MalePlayer", (string)save.Attribute("Name"));
            Assert.Null(save.Attribute("Guid"));
            EntityData reloaded = new(database, save);
            ValuesDictionary playerValues = reloaded.ValuesDictionary.GetValue<ValuesDictionary>("Player");
            Assert.Equal(CreatureCategory.LandOther, playerValues.GetValue<CreatureCategory>("Category"));
            Assert.Equal("Game.ComponentPlayer", playerValues.GetValue<string>("Class"));
            Assert.Equal(typeof(ComponentPlayerEating).FullName,
                reloaded.ValuesDictionary.GetValue<ValuesDictionary>("PlayerEating").GetValue<string>("Class"));
            Assert.Equal(typeof(ComponentPlayerHammerAttack).FullName,
                reloaded.ValuesDictionary.GetValue<ValuesDictionary>("PlayerHammerAttack").GetValue<string>("Class"));
        }
        finally {
            EntityResourceManager.BeginLoad();
        }
    }

    [Fact]
    public void ComponentOverridesReuseInheritedMembersAndCanSelectAnotherTemplate() {
        const string entities = """
            Creatures:
              Variant:
                Inherit: Base
                Components:
                  - Body:
                      Mass: 350
                  - Feed:
                      Use: RandomPeckBehavior
                      Enabled: false
              Base:
                Components:
                  - Body
                  - Feed: RandomFeedBehavior
            """;
        object loader = Activator.CreateInstance(LoaderType);
        AddFile.Invoke(loader, ["components.yml", """
            Components:
              Component:
                Abstract: true
              Body:
                Mass: 10.0
              RandomFeedBehavior:
                Enabled: true
              RandomPeckBehavior:
                Enabled: true
            """, "Components"]);
        AddFile.Invoke(loader, ["entities.yml", entities, "Creatures"]);

        try {
            EntityResourceManager.Load(entities, "entities.yml");
            GameDatabase database = new((Database)Build.Invoke(loader, null)) {
                ApplyEntityTemplateDefaults = EntityResourceManager.ApplyOverrides
            };
            DatabaseObject variant = database.Database.FindDatabaseObject("Variant", database.EntityTemplateType, true);
            Assert.Equal("Feed", Assert.Single(variant.GetExplicitNestingChildren(database.MemberComponentTemplateType, true)).Name);
            ValuesDictionary values = database.CreateEntityTemplateValues(variant);
            Assert.Equal(350f, values.GetValue<ValuesDictionary>("Body").GetValue<float>("Mass"));
            ValuesDictionary feed = values.GetValue<ValuesDictionary>("Feed");
            Assert.Equal("RandomPeckBehavior", feed.DatabaseObject.ExplicitInheritanceParent.Name);
            Assert.False(feed.GetValue<bool>("Enabled"));
            Assert.False(feed.ContainsKey("Use"));
        }
        finally {
            EntityResourceManager.BeginLoad();
        }
    }

    [Fact]
    public void UnknownMountReportsItsSource() {
        object loader = Activator.CreateInstance(LoaderType);
        AddFile.Invoke(loader, ["sample.yml", """
            Creatures:
              Sample:
                Components:
                  - MissingComponent
            """, "Creatures"]);
        TargetInvocationException error = Assert.Throws<TargetInvocationException>(() => Build.Invoke(loader, null));
        Assert.Contains("sample.yml/Sample/Components/MissingComponent", Assert.IsType<InvalidDataException>(error.InnerException).Message);
        Assert.Contains("MissingComponent", error.InnerException.Message);
    }

    [Theory]
    [InlineData("Msaas", "350", "parameter is not declared")]
    [InlineData("Mass", "heavy", "cannot convert to Single")]
    public void InvalidOverrideReportsItsFileAndField(string field, string value, string diagnostic) {
        const string source = "020-Land Animals.yml";
        string entities = $"""
            Creatures:
              Animal:
                Components:
                  - Body:
                      {field}: {value}
            """;
        object loader = Activator.CreateInstance(LoaderType);
        AddFile.Invoke(loader, ["components.yml", """
            Components:
              Component:
                Abstract: true
              Body:
                Mass: 10.0
            """, "Components"]);
        AddFile.Invoke(loader, [source, entities, "Creatures"]);

        try {
            EntityResourceManager.Load(entities, source);
            GameDatabase database = new((Database)Build.Invoke(loader, null)) {
                ApplyEntityTemplateDefaults = EntityResourceManager.ApplyOverrides
            };
            DatabaseObject animal = database.Database.FindDatabaseObject("Animal", database.EntityTemplateType, true);
            InvalidDataException error = Assert.Throws<InvalidDataException>(() => database.CreateEntityTemplateValues(animal));
            Assert.Contains($"{source}/Animal/Components/Body/{field}", error.Message);
            Assert.Contains(diagnostic, error.Message);
        }
        finally {
            EntityResourceManager.BeginLoad();
        }
    }

    [Fact]
    public void MissingRequiredSubsystemReportsItsId() {
        TargetInvocationException error = Assert.Throws<TargetInvocationException>(() => BuildBuiltInDatabase(removedMount: "Players"));
        Assert.Contains("GameProject: missing subsystem 'Players'", Assert.IsType<InvalidDataException>(error.InnerException).Message);
    }

    static string ResourcesPath => Path.Combine(AppContext.BaseDirectory, "CreatureResources");

    internal static Database BuildBuiltInDatabase(string removedMount = null) {
        object loader = Activator.CreateInstance(LoaderType);
        foreach ((string directory, string section) in new[] {
            ("Components", "Components"), ("Subsystems", "Subsystems"), ("Projects", "Projects"), ("Entities", "Creatures")
        }) {
            foreach (string path in Directory.GetFiles(Path.Combine(ResourcesPath, directory), "*.yml").Order(StringComparer.Ordinal)) {
                string content = File.ReadAllText(path);
                if (section == "Projects" && removedMount != null) {
                    content = string.Join('\n', content.Split('\n').Where(line => line.Trim() != $"- {removedMount}"));
                }
                AddFile.Invoke(loader, [path, content, section]);
            }
        }
        return (Database)Build.Invoke(loader, null);
    }
}
