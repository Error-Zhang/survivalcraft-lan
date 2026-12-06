var project = Game.GameManager.Project;
var player = project.FindSubsystem<Game.SubsystemPlayers>()
    .ComponentPlayers.FirstOrDefault(candidate => candidate.PlayerData.IsMainPlayer);
if (player == null) {
    return "missing-player";
}

int chunkX = __CHUNK_X__;
int chunkZ = __CHUNK_Z__;

var position = new Engine.Vector3(
    (chunkX << Game.TerrainChunk.SizeBits) + 8f,
    Game.TerrainChunk.Height - 10f,
    (chunkZ << Game.TerrainChunk.SizeBits) + 8f);

var body = player.ComponentBody;
if (Engine.Vector3.DistanceSquared(body.Position, position) > 1f) {
    body.Position = position;
    body.Velocity = Engine.Vector3.Zero;
    body.IsGravityEnabled = false;
    player.ComponentLocomotion.IsCreativeFlyEnabled = true;
    player.ComponentCreatureModel.Update(0f);
    player.GameWidget.ActiveCamera.Update(0f);
}

return string.Format(
    System.Globalization.CultureInfo.InvariantCulture,
    "chunkX={0};chunkZ={1};requested=True",
    chunkX,
    chunkZ);
