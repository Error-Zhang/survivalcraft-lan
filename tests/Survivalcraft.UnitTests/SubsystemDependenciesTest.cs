using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class SubsystemDependenciesTest {
    static readonly Func<string, IEnumerable<ValuesDictionary>, IReadOnlyList<string>> GetLoadOrder =
        typeof(Project).Assembly.GetType("GameEntitySystem.SubsystemDependencies", true)
            .GetMethod("GetLoadOrder")!
            .CreateDelegate<Func<string, IEnumerable<ValuesDictionary>, IReadOnlyList<string>>>();

    static readonly DatabaseObjectType MemberType = CreateMemberType();

    [Fact]
    public void PreservesDeclarationAndDependencyOrderAcrossOneShotInput() {
        int enumerations = 0;

        Assert.Equal(
            ["Left", "Shared", "Right", "Root", "Free"],
            GetLoadOrder("Test", Members()));

        IEnumerable<ValuesDictionary> Members() {
            Assert.Equal(1, ++enumerations);
            yield return Member("Root", "Left", "Right", "Left", "Shared");
            yield return Member("Free");
            yield return Member("Right", "Shared");
            yield return Member("Shared");
            yield return Member("Left");
        }
    }

    [Fact]
    public void ReportsTheCycleWithoutIncludingTheUnrelatedPathToIt() {
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
            GetLoadOrder("Test", [Member("Start", "A"), Member("A", "B"), Member("B", "C"), Member("C", "A")]));

        Assert.Equal("Project 'Test' has a subsystem dependency cycle: A -> B -> C -> A.", failure.Message);
    }

    [Fact]
    public void ReportsTheRequestingSubsystemAndMissingName() {
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
            GetLoadOrder("Test", [Member("Terrain"), Member("Pathfinding", "terrain")]));

        Assert.Equal("Project 'Test': subsystem 'Pathfinding' requires missing subsystem 'terrain'.", failure.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void ReportsThePositionOfAnEmptyDependency(string emptyDependency) {
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
            GetLoadOrder("Test", [Member("Root", "Child", emptyDependency), Member("Child")]));

        Assert.Equal("Project 'Test': subsystem 'Root' has an empty dependency at position 2.", failure.Message);
    }

    [Fact]
    public void ReportsDuplicateDeclarationsWithTheProjectAndSubsystemName() {
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
            GetLoadOrder("Test", [Member("Terrain"), Member("Terrain")]));

        Assert.Equal("Project 'Test' declares subsystem 'Terrain' more than once.", failure.Message);
    }

    static DatabaseObjectType CreateMemberType() {
        DatabaseObjectType type = new("MemberSubsystemTemplate", false);
        type.InitializeRelations(null, null, null);
        return type;
    }

    static ValuesDictionary Member(string name, params string[] dependencies) {
        ValuesDictionary member = new() { DatabaseObject = new DatabaseObject(MemberType, name) };
        member.SetValue("Dependencies", dependencies);
        return member;
    }
}