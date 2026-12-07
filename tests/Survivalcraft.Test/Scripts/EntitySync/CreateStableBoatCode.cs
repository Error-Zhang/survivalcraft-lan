var project = Game.GameManager.Project;
var players = project.FindSubsystem<Game.SubsystemPlayers>();
var player = players.ComponentPlayers.FirstOrDefault(p => p.PlayerData.IsMainPlayer)
    ?? throw new InvalidOperationException("The server player must be active before placing a test boat.");
var terrain = project.FindSubsystem<Game.SubsystemTerrain>();
var entity = Game.DatabaseManager.CreateEntity(project, "Boat", true);
var body = entity.FindComponent<Game.ComponentBody>(true);
var target = Game.Terrain.ToCell(player.ComponentBody.Position + new Engine.Vector3(__X_OFFSET__f, __Y_OFFSET__f, __Z_OFFSET__f));
float height = Math.Clamp(target.Y, 2, Game.TerrainColumn.Height - 4);
body.Position = new Engine.Vector3(target.X + 0.5f, height, target.Z + 0.5f);
body.Rotation = Engine.Quaternion.Identity;
body.IsGravityEnabled = false;
var margin = new Engine.Vector3(0.25f);
var clearance = new Engine.BoundingBox(body.BoundingBox.Min - margin, body.BoundingBox.Max + margin);
terrain.TerrainUpdater.UpdateFullySynchronously();
if (!terrain.TerrainUpdater.AreCollisionSectionsLoaded(clearance)) {
    throw new InvalidOperationException($"Test boat collision sections are missing at {body.Position}.");
}
var min = Game.Terrain.ToCell(clearance.Min);
var max = Game.Terrain.ToCell(clearance.Max);
for (int x = min.X; x <= max.X; x++) {
    for (int y = min.Y; y <= max.Y; y++) {
        for (int z = min.Z; z <= max.Z; z++) {
            terrain.ChangeCell(x, y, z, Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Air));
            if (terrain.Terrain.GetCellContents(x, y, z) != Game.BuiltInBlocks.Air) {
                throw new InvalidOperationException($"Test boat clearance could not be prepared at ({x}, {y}, {z}).");
            }
        }
    }
}
var damage = entity.FindComponent<Game.ComponentDamage>(true);
damage.Hitpoints = 1f;
damage.m_lastHitpoints = 1f;
var spawn = entity.FindComponent<Game.ComponentSpawn>();
if (spawn != null) {
    spawn.SpawnDuration = 0f;
    spawn.AutoDespawn = false;
    spawn.DespawnTime = null;
}
project.AddEntity(entity);
return entity.Id;
