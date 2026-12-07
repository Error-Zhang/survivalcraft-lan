using Engine;
using Engine.Graphics;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ModelBoneLookupTest {
    [Fact]
    public void FindsBonesAndAliasesWithoutChangingFirstDuplicateSelection() {
        using Model model = new();
        ModelBone root = model.NewBone("Root", Matrix.Identity, null);
        ModelBone first = model.NewBone("Hand", Matrix.Identity, root);
        ModelBone duplicate = model.NewBone("Hand", Matrix.Identity, root);
        model.BoneAliases = new Dictionary<string, string> {
            ["HandAlias"] = "Hand"
        };

        Assert.Same(root, model.FindBone("Root"));
        Assert.Same(first, model.FindBone("Hand"));
        Assert.Same(first, model.FindBone("HandAlias"));
        Assert.NotSame(first, duplicate);
        Assert.Null(model.FindBone("Missing", throwIfNotFound: false));
    }
}
