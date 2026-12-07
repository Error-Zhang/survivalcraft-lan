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
    public void TemplateBindingsResolveLegacyNamesAndFallBackToModTypes() {
        const string legacyName = "Game.LegacyComponentMiner";
        GameDatabase database = new(BuildBuiltInDatabase(), new Dictionary<string, TemplateTypeBinding> {
            [legacyName] = new(typeof(ComponentMiner), static () => new ComponentMiner())
        });

        Assert.Equal(typeof(ComponentMiner), database.ResolveTemplateType(legacyName, false, true));
        Assert.Equal(typeof(YamlGameDatabaseTest), database.ResolveTemplateType(typeof(YamlGameDatabaseTest).FullName, false, true));
        Assert.Null(database.ResolveTemplateType("Mod.OptionalMissingComponent", false, false));
    }

    [Fact]
    public void PublishedEntityNamesFindTheSameBuiltInTemplatesAsTheDatabase() {
        GameDatabase database = new(BuildBuiltInDatabase());
        DatabaseObject[] templates = database.Database.Root.GetExplicitNestingChildren(database.EntityTemplateType, true).ToArray();
        Assert.NotEmpty(templates);
        foreach (DatabaseObject template in templates) {
            Assert.Same(template, database.FindEntityTemplate(template.Name, true));
        }

        database.PublishTemplates();

        foreach (DatabaseObject template in templates) {
            Assert.Same(database.Database.FindDatabaseObject(template.Name, database.EntityTemplateType, true),
                database.FindEntityTemplate(template.Name, true));
        }
        foreach (string missing in new[] { "maleplayer", WorldsManager.WorldProjectTemplateName, null }) {
            Assert.Null(database.FindEntityTemplate(missing, false));
            InvalidOperationException expected = Assert.Throws<InvalidOperationException>(() =>
                database.Database.FindDatabaseObject(missing, database.EntityTemplateType, true));
            InvalidOperationException actual = Assert.Throws<InvalidOperationException>(() => database.FindEntityTemplate(missing, true));
            Assert.Equal(expected.Message, actual.Message);
        }
    }

    [Fact]
    public void PublishedEntityNamesReflectRenamedReplacedAndDetachedTemplates() {
        const string originalName = "MalePlayer";
        const string renamed = "RenamedPlayer";
        GameDatabase database = new(BuildBuiltInDatabase());
        database.PublishTemplates();
        DatabaseObject player = database.FindEntityTemplate(originalName, true);

        player.Name = renamed;

        Assert.Null(database.FindEntityTemplate(originalName, false));
        Assert.Same(player, database.FindEntityTemplate(renamed, true));

        DatabaseObject replacement = new(database.EntityTemplateType, originalName) { NestingParent = database.Database.Root };
        Assert.Same(replacement, database.FindEntityTemplate(originalName, true));
        database.PublishTemplates();
        replacement.NestingParent = null;

        Assert.Null(database.FindEntityTemplate(originalName, false));
        Assert.Same(player, database.FindEntityTemplate(renamed, true));
    }

    [Fact]
    public void PublishedDefaultsAreIsolatedFromEntityAndProjectOverrides() {
        GameDatabase database = new(BuildBuiltInDatabase());
        database.PublishTemplates();
        TemplateCaptureProject project = new() { m_gameDatabase = database };
        DatabaseObject player = database.FindEntityTemplate("MalePlayer", true);
        float defaultMass = database.CreateEntityTemplateValues(player).GetValue<ValuesDictionary>("Body").GetValue<float>("Mass");
        ValuesDictionary body = new();
        body.SetValue("Mass", defaultMass + 10f);
        ValuesDictionary overrides = new();
        overrides.SetValue("Body", body);

        Entity first = DatabaseManager.CreateEntity(project, player.Name, overrides, true);
        Entity second = DatabaseManager.CreateEntity(project, player.Name, true);
        Assert.Equal(defaultMass + 10f, first.ValuesDictionary.GetValue<ValuesDictionary>("Body").GetValue<float>("Mass"));
        Assert.Equal(defaultMass, second.ValuesDictionary.GetValue<ValuesDictionary>("Body").GetValue<float>("Mass"));

        DatabaseObject template = database.Database.FindDatabaseObject(WorldsManager.WorldProjectTemplateName, database.ProjectTemplateType, true);
        ProjectData firstWorld = new(database, template, null);
        ProjectData secondWorld = new(database, template, null);
        string[] firstDependencies = firstWorld.ValuesDictionary.GetValue<ValuesDictionary>("Players").GetValue<string[]>("Dependencies");
        firstDependencies[0] = "ChangedForThisWorld";
        Assert.Equal(new[] { "GameInfo", "Terrain" },
            secondWorld.ValuesDictionary.GetValue<ValuesDictionary>("Players").GetValue<string[]>("Dependencies"));
    }

    sealed class TemplateCaptureProject : Project {
        public override Entity CreateEntity(ValuesDictionary valuesDictionary, int entityId = 0) =>
            new() { m_valuesDictionary = valuesDictionary };
    }

    [Fact]
    public void PublishingRejectsCyclesIntroducedByDatabaseConfiguration() {
        GameDatabase database = new(BuildBuiltInDatabase());
        DatabaseObject project = database.Database.FindDatabaseObject(WorldsManager.WorldProjectTemplateName, database.ProjectTemplateType, true);
        DatabaseObject gameInfo = project.FindExplicitNestedChild("GameInfo", database.MemberSubsystemTemplateType, true, true);
        gameInfo.SetNestedValue("Dependencies", new[] { "Players" });

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(database.PublishTemplates);
        Assert.Contains("GameProject", error.Message);
        Assert.Contains("dependency cycle", error.Message);
        Assert.Contains("GameInfo -> Players", error.Message);
        Assert.Contains("Players -> GameInfo", error.Message);
    }

    [Fact]
    public void SubsystemPhasesHonorLongDependencyChains() {
        const string probeClass = "Test.LifecycleProbe";
        const int subsystemCount = 110;
        GameDatabase database = new(BuildBuiltInDatabase(), new Dictionary<string, TemplateTypeBinding> {
            [probeClass] = new(typeof(LifecycleProbe), static () => new LifecycleProbe())
        });
        DatabaseObject template = database.Database.FindDatabaseObject(WorldsManager.WorldProjectTemplateName, database.ProjectTemplateType, true);
        ProjectData data = new(database, template, null);
        data.ValuesDictionary.Clear();
        for (int index = 0; index < subsystemCount; index++) {
            string name = $"Probe{index}";
            ValuesDictionary values = new() { DatabaseObject = new DatabaseObject(database.MemberSubsystemTemplateType, name) };
            values.SetValue("Class", probeClass);
            values.SetValue("IsOptional", false);
            values.SetValue("Dependencies", index == subsystemCount - 1 ? Array.Empty<string>() : new[] { $"Probe{index + 1}" });
            data.ValuesDictionary.SetValue(name, values);
        }

        using Project project = new(database, data);
        Assert.Equal(subsystemCount, project.Subsystems.Count);
        Assert.All(project.Subsystems, subsystem => Assert.True(Assert.IsType<LifecycleProbe>(subsystem).Ready));
    }

    public sealed class LifecycleProbe : Subsystem {
        public bool Bound { get; private set; }
        public bool Loaded { get; private set; }
        public bool Ready { get; private set; }

        public override void BindDependencies() {
            Assert.All(Project.Subsystems.OfType<LifecycleProbe>(), subsystem => Assert.False(subsystem.Loaded));
            Bound = true;
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            Assert.All(Project.Subsystems.OfType<LifecycleProbe>(), subsystem => Assert.True(subsystem.Bound));
            foreach (string dependency in valuesDictionary.GetValue("Dependencies", Array.Empty<string>())) {
                Assert.True(Project.FindSubsystem<LifecycleProbe>(dependency, true).Loaded);
            }
            Loaded = true;
        }

        public override void OnProjectReady() {
            Assert.All(Project.Subsystems.OfType<LifecycleProbe>(), subsystem => Assert.True(subsystem.Loaded));
            Ready = true;
        }
    }

    [Fact]
    public void DatabaseLoadsNamedTemplatesAndRoundTripsPlayer() {
        GameDatabase database = new(BuildBuiltInDatabase()) {
            ApplyEntityTemplateDefaults = EntityResourceManager.ApplyOverrides
        };
        DatabaseObject root = database.Database.Root;
        Assert.Equal(83, root.GetExplicitNestingChildren(database.EntityTemplateType, true).Count());
        Assert.Equal(91, root.GetExplicitNestingChildren(database.ComponentTemplateType, true).Count());
        Assert.Equal(116, root.GetExplicitNestingChildren(database.SubsystemTemplateType, true).Count());
        DatabaseObject project = Assert.Single(root.GetExplicitNestingChildren(database.ProjectTemplateType, true));
        Assert.Equal(WorldsManager.WorldProjectTemplateName, project.Name);
        ValuesDictionary projectValues = new();
        projectValues.PopulateFromDatabaseObject(project);
        ValuesDictionary network = projectValues.GetValue<ValuesDictionary>("Network");
        Assert.Equal(typeof(Game.Network.SubsystemNetwork).FullName, network.GetValue<string>("Class"));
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

    [Theory]
    [InlineData(-1)]
    [InlineData(262144)]
    public void InvalidLootDataReportsItsEntityAndSource(int data) {
        const string source = "loot.yml";
        string entities = $"""
            Creatures:
              LootBoundFixture:
                Loot:
                  - Block: example.mod:sample_block
                    Data: {data}
            """;

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => EntityResourceManager.Load(entities, source));
        Assert.Contains(source, error.Message);
        Assert.Contains("LootBoundFixture", error.Message);
        Assert.Contains("loot Data between 0 and 262143", error.Message);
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
