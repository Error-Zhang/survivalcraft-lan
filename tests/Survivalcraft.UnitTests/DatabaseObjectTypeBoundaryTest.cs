using System.Collections.Generic;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class DatabaseObjectTypeBoundaryTest
{
    [Fact]
    public void RelationCollectionsExposeReadOnlyViews()
    {
        DatabaseObjectType root = new("Root", false);
        DatabaseObjectType child = new("Child", false);
        child.InitializeRelations([root], [root], null);

        IList<DatabaseObjectType> nestingParents = Assert.IsAssignableFrom<IList<DatabaseObjectType>>(child.AllowedNestingParents);
        IList<DatabaseObjectType> inheritanceParents = Assert.IsAssignableFrom<IList<DatabaseObjectType>>(child.AllowedInheritanceParents);
        IList<DatabaseObjectType> nestingChildren = Assert.IsAssignableFrom<IList<DatabaseObjectType>>(root.AllowedNestingChildren);
        IList<DatabaseObjectType> inheritanceChildren = Assert.IsAssignableFrom<IList<DatabaseObjectType>>(root.AllowedInheritanceChildren);

        Assert.Throws<NotSupportedException>(() => nestingParents.Add(child));
        Assert.Throws<NotSupportedException>(() => inheritanceParents.Add(child));
        Assert.Throws<NotSupportedException>(() => nestingChildren.Add(child));
        Assert.Throws<NotSupportedException>(() => inheritanceChildren.Add(child));
    }
}
