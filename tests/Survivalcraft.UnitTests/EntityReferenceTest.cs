using Game;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class EntityReferenceTest {
    [Fact]
    public void NamedReferenceRoundTripsAndFindsItsComponent() {
        using Project project = new() { PostponeFireEntityAddedEvents = false };
        project.RegisterSubsystem(new SubsystemNames());
        Entity target = new() { m_project = project, m_components = [] };
        Entity local = new() { m_project = project, m_components = [] };
        DatabaseObjectType memberType = new("MemberComponent", false);
        memberType.InitializeRelations(null, null, null);
        ComponentName name = new() {
            m_entity = target,
            m_name = "Bridge",
            m_valuesDictionary = new ValuesDictionary { DatabaseObject = new DatabaseObject(memberType, "Name") }
        };
        target.Components.Add(name);
        project.AddEntity(target);
        project.AddEntity(local);

        EntityReference reference = EntityReference.FromReferenceString(EntityReference.FromName(name).ReferenceString);

        Assert.Equal("name:Bridge:Name", reference.ReferenceString);
        Assert.Same(name, reference.GetComponent<ComponentName>(local, null, throwIfNotFound: true));
        Assert.Same(target, EntityReference.FromReferenceString("name:Bridge").GetEntity(local, null, throwIfNotFound: true));
        Assert.Same(target, EntityReference.FromReferenceString(EntityReference.FromId(target).ReferenceString).GetEntity(local, null, true));
    }

    [Theory]
    [InlineData(null, "null:")]
    [InlineData("Body", "local:Body")]
    [InlineData("id:42", "id:42:")]
    [InlineData("name:Bridge", "name:Bridge:")]
    public void ReferenceUsesCanonicalFieldSeparators(string text, string canonical) =>
        Assert.Equal(canonical, EntityReference.FromReferenceString(text).ReferenceString);

    [Theory]
    [InlineData("name:Bridge:Body:extra")]
    [InlineData("local:Body:extra")]
    [InlineData("unknown:Body")]
    public void InvalidReferenceFieldsAreRejected(string text) =>
        Assert.Throws<FormatException>(() => EntityReference.FromReferenceString(text));
}
