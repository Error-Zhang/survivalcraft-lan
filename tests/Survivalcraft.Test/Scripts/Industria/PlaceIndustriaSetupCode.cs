var terrain = Game.GameManager.Project.FindSubsystem<Game.SubsystemTerrain>();
var origin = new Engine.Point3(@@0@@, @@1@@, @@2@@);
long support = Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Granite, 0, 0);
long generator = SCIENEW.DevicesBlockManager.GetDeviceValueByType<SCIENEW.CreativeGeneratorDevice>();
long wire = SCIENEW.DevicesBlockManager.GetDeviceValueByType<SCIENEW.CopperWireDevice>();
long furnace = SCIENEW.DevicesBlockManager.GetDeviceValueByType<SCIENEW.ElectricFurnaceDevice>();
long cell = SCIENEW.DevicesBlockManager.GetDeviceValueByType<SCIENEW.GalvanicCellDevice>();
long tank = SCIENEW.DevicesBlockManager.GetDeviceValueByType<SCIENEW.FluidTankDevice>();
for (int i = 0; i < 5; i++)
{
    terrain.ChangeCell(origin.X + i, origin.Y - 1, origin.Z, support);
}
terrain.ChangeCell(origin.X, origin.Y, origin.Z, generator);
terrain.ChangeCell(origin.X + 1, origin.Y, origin.Z, wire);
terrain.ChangeCell(origin.X + 2, origin.Y, origin.Z, furnace);
terrain.ChangeCell(origin.X + 3, origin.Y, origin.Z, cell);
terrain.ChangeCell(origin.X + 4, origin.Y, origin.Z, tank);
return string.Format("{0},{1},{2},{3},{4}", generator, wire, furnace, cell, tank);
