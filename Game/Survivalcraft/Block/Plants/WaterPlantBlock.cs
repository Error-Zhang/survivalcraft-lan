using Engine;

namespace Game {
    public abstract class WaterPlantBlock : WaterBlock {
        public override BlockPlacementData GetPlacementValue(SubsystemTerrain subsystemTerrain,
            ComponentMiner componentMiner,
            long value,
            TerrainRaycastResult raycastResult) {
            Point3 point = raycastResult.CellFace.Point + CellFace.FaceToPoint3(raycastResult.CellFace.Face);
            long cellValue = subsystemTerrain.Terrain.GetCellValue(point.X, point.Y, point.Z);
            int num = Terrain.ExtractContents(cellValue);
            int data = Terrain.ExtractData(cellValue);
            BlockPlacementData result;
            if (BlockRegistry.Current.Blocks[num] is WaterBlock) {
                result = default;
                result.CellFace = raycastResult.CellFace;
                result.Value = Terrain.MakeBlockValue(BlockIndex, 0, data);
                return result;
            }
            result = default;
            return result;
        }
    }
}