using Engine;

namespace Game {
    public interface IFurnitureAppearance {
        GeometrySubsetType GetFurnitureSubsetType(long value) => GeometrySubsetType.Opaque;
        Color? GetFurnitureColor(long value, SubsystemPalette palette) => null;
        bool IsFurnitureEmissive(long value) => false;
    }
}
