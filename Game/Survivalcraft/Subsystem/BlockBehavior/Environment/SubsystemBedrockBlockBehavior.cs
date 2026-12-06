using TemplatesDatabase;

namespace Game;

[SubsystemTemplate("BedrockBlockBehavior", OptionalMount = true)]
public class SubsystemBedrockBlockBehavior : SubsystemBlockBehavior, IDrawable {
    public override int[] HandledBlocks => [Registry.BuiltIn.Bedrock];

    public int[] DrawOrders => [2];

    public override bool OnInteract(TerrainRaycastResult raycastResult, ComponentMiner componentMiner) {
        return base.OnInteract(raycastResult, componentMiner);
    }

    public void Draw(Camera camera, int drawOrder) {
    }

    public override void Load(ValuesDictionary valuesDictionary) {
        base.Load(valuesDictionary);
    }
}
