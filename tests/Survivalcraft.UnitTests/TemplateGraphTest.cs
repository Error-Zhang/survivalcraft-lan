using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class TemplateGraphTest {
    [Fact]
    public void BuilderAdoptsExistingChildrenAndRejectsABranchWithUnknownTypeWithoutChanges() {
        (DatabaseObjectType rootType, DatabaseObjectType branchType, DatabaseObjectType leafType) = CreateTypes();
        DatabaseObject sourceRoot = new(rootType, "source");
        DatabaseObject branch = new(branchType, "branch") { NestingParent = sourceRoot };
        DatabaseObject leaf = new(leafType, "leaf", 17) { NestingParent = branch };

        Assert.Throws<InvalidOperationException>(() => new Database(sourceRoot, [rootType, branchType]));
        Assert.Null(sourceRoot.Database);
        Assert.Null(branch.Database);
        Assert.Null(leaf.Database);
        Assert.Same(branch, sourceRoot.FindExplicitNestedChild("branch", branchType, true, true));

        Database source = new(sourceRoot, [rootType, branchType, leafType]);
        Assert.Same(source, sourceRoot.Database);
        Assert.Same(source, branch.Database);
        Assert.Same(source, leaf.Database);
        Assert.Throws<InvalidOperationException>(() => new Database(sourceRoot, [rootType, branchType, leafType]));
        Assert.Same(source, leaf.Database);
    }

    [Fact]
    public void ReparentingValidatesEveryDescendantBeforeChangingEitherDatabase() {
        (DatabaseObjectType rootType, DatabaseObjectType branchType, DatabaseObjectType leafType) = CreateTypes();
        Database source = new(new DatabaseObject(rootType, "source"), [rootType, branchType, leafType]);
        Database incomplete = new(new DatabaseObject(rootType, "invalid"), [rootType, branchType]);
        Database destination = new(new DatabaseObject(rootType, "destination"), [rootType, branchType, leafType]);
        DatabaseObject branch = new(branchType, "branch") { NestingParent = source.Root };
        DatabaseObject leaf = new(leafType, "leaf", 17) { NestingParent = branch };

        Assert.Throws<InvalidOperationException>(() => branch.NestingParent = incomplete.Root);
        Assert.Same(source.Root, branch.NestingParent);
        Assert.Same(source, branch.Database);
        Assert.Same(source, leaf.Database);
        Assert.Same(branch, source.FindDatabaseObject("branch", branchType, true));
        Assert.Empty(incomplete.Root.GetExplicitNestingChildren(null, true));

        branch.NestingParent = destination.Root;
        Assert.Empty(source.Root.GetExplicitNestingChildren(null, true));
        Assert.Same(destination, branch.Database);
        Assert.Same(destination, leaf.Database);
        Assert.Same(destination.Root, leaf.NestingRoot);
        Assert.Same(branch, destination.FindDatabaseObject("branch", branchType, true));

        branch.NestingParent = null;
        Assert.Null(branch.Database);
        Assert.Null(leaf.Database);
        Assert.Same(branch, leaf.NestingParent);
    }

    [Fact]
    public void EffectiveChildrenKeepLocalOverridesAndDeclarationOrder() {
        (_, DatabaseObjectType branchType, DatabaseObjectType leafType) = CreateTypes();
        DatabaseObject template = new(branchType, "template");
        _ = new DatabaseObject(leafType, "shared", 17) { NestingParent = template };
        DatabaseObject inherited = new(leafType, "inherited", 18) { NestingParent = template };
        DatabaseObject variant = new(branchType, "variant") { ExplicitInheritanceParent = template };
        DatabaseObject local = new(leafType, "local", 19) { NestingParent = variant };
        DatabaseObject replacement = new(leafType, "shared", 20) { NestingParent = variant };

        Assert.Equal(new[] { local, replacement, inherited }, variant.GetEffectiveNestingChildren(leafType, true));
    }

    [Fact]
    public void ProceduralReferencesResolveAllNamedAndRelativeSegments() {
        (DatabaseObjectType rootType, DatabaseObjectType branchType, DatabaseObjectType leafType) = CreateTypes();
        DatabaseObject root = new(rootType, "root");
        DatabaseObject branch = new(branchType, "branch") { NestingParent = root };
        DatabaseObject leaf = new(leafType, "leaf", 17) { NestingParent = branch };

        Assert.Same(leaf, ProceduralValue.ResolveReference(root, "branch/leaf"));
        Assert.Same(leaf, ProceduralValue.ResolveReference(branch, "../branch/leaf"));
        Assert.Null(ProceduralValue.ResolveReference(root, "branch/missing"));
        Assert.Equal(17, new ProceduralValue { Procedure = "%branch/leaf%" }.Parse(root));
    }

    private static (DatabaseObjectType Root, DatabaseObjectType Branch, DatabaseObjectType Leaf) CreateTypes() {
        DatabaseObjectType root = new("Root", false);
        DatabaseObjectType branch = new("Branch", false);
        DatabaseObjectType leaf = new("Leaf", true);
        root.InitializeRelations(null, null, null);
        branch.InitializeRelations([root], [branch], leaf);
        leaf.InitializeRelations([branch], [leaf], null);
        return (root, branch, leaf);
    }
}
