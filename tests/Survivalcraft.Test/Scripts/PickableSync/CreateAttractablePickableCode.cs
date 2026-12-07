var project = Game.GameManager.Project;
var pickables = project.FindSubsystem<Game.SubsystemPickables>();
var player = project.FindSubsystem<Game.SubsystemPlayers>().ComponentPlayers.FirstOrDefault(p => p.PlayerData.IsMainPlayer)
    ?? throw new InvalidOperationException("The host player must be active before creating the attractable pickable.");
var terrain = project.FindSubsystem<Game.SubsystemTerrain>();
var gathererPosition = player.ComponentBody.Position + new Engine.Vector3(0f, 0.75f, 0f);
var cell = Game.Terrain.ToCell(gathererPosition + new Engine.Vector3(3f, 0f, 0f));
int supportY = Math.Clamp(cell.Y - 1, 0, Game.TerrainColumn.Height - 3);
var support = new Engine.Vector3(cell.X, supportY, cell.Z);
var clearance = new Engine.BoundingBox(support, support + new Engine.Vector3(0f, 2f, 0f));
terrain.TerrainUpdater.UpdateFullySynchronously();
if (!terrain.TerrainUpdater.AreCollisionSectionsLoaded(clearance)) {
    throw new InvalidOperationException($"Pickable spawn sections are missing above ({cell.X}, {supportY}, {cell.Z}).");
}

terrain.ChangeCell(cell.X, supportY, cell.Z, Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Granite));
terrain.ChangeCell(cell.X, supportY + 1, cell.Z, Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Air));
terrain.ChangeCell(cell.X, supportY + 2, cell.Z, Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Air));
if (terrain.Terrain.GetCellContents(cell.X, supportY, cell.Z) != Game.BuiltInBlocks.Granite
    || terrain.Terrain.GetCellContents(cell.X, supportY + 1, cell.Z) != Game.BuiltInBlocks.Air
    || terrain.Terrain.GetCellContents(cell.X, supportY + 2, cell.Z) != Game.BuiltInBlocks.Air) {
    throw new InvalidOperationException($"Pickable spawn clearance could not be prepared above ({cell.X}, {supportY}, {cell.Z}).");
}

var position = support + new Engine.Vector3(0.5f, 1.25f, 0.5f);
var pickable = pickables.AddPickable(Game.Terrain.MakeBlockValue(__CONTENTS__), 1, position, Engine.Vector3.Zero, null)
    ?? throw new InvalidOperationException("The host did not create the attractable pickable.");
// 显式触发吸附之前，主机也要暂停自动拾取。
pickable.CreationTime = pickables.m_subsystemGameInfo.TotalElapsedGameTime + 60.0;
pickable.MaxTimeExist = 9999f;
return string.Format(System.Globalization.CultureInfo.InvariantCulture, "id={0};value={1};count={2};pos={3:R},{4:R},{5:R};fly=null", pickable.Id, pickable.Value, pickable.Count, pickable.Position.X, pickable.Position.Y, pickable.Position.Z);
