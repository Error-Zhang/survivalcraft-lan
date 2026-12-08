using Engine;

namespace Game;

/// <summary>
/// 方块资源布局的无窗口元数据。这里不创建纹理或图形设备资源。
/// </summary>
internal static class BlockAssetCatalog {
    internal static Vector4[] SlotTexCoords { get; private set; } = [];

    internal static void Initialize() {
        using Stream layout = ContentManager.GetStream(BlocksTexturesManager.DefaultAtlasAsset + ".json")
            ?? throw new InvalidDataException("Missing generated block atlas layout.");
        BlockTextureAtlas.Load(layout);
        RecalculateSlotTexCoords();
    }

    internal static void RecalculateSlotTexCoords() {
        Vector4[] coordinates = new Vector4[BlockTextureAtlas.SlotCount];
        for (int i = 0; i < coordinates.Length; i++) {
            Vector4 bounds = BlockTextureAtlas.GetBounds(i);
            float insetX = (bounds.Z - bounds.X) * 0.001f;
            float insetY = (bounds.W - bounds.Y) * 0.001f;
            coordinates[i] = new Vector4(bounds.X + insetX, bounds.Y + insetY, bounds.Z - insetX, bounds.W - insetY);
        }
        SlotTexCoords = coordinates;
    }
}
