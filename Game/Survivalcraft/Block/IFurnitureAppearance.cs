using Engine;

namespace Game {
    public interface IFurnitureAppearance {
        GeometrySubsetType GetFurnitureSubsetType(int value) => GeometrySubsetType.Opaque;
        Color? GetFurnitureColor(int value, SubsystemPalette palette) => null;
        bool IsFurnitureEmissive(int value) => false;
    }
}
