var project = GameManager.Project;
if (project == null) {
    return "missing";
}

var player = project.FindSubsystem<SubsystemPlayers>()
    .ComponentPlayers
    .FirstOrDefault(p => p.PlayerData.IsMainPlayer);

var body = player?.ComponentBody;
var locomotion = player?.ComponentLocomotion;
if (body == null || locomotion == null) {
    return "missing";
}

body.IsGravityEnabled = false;
body.CrouchFactor = __CROUCH_FACTOR__f;
body.TargetCrouchFactor = __CROUCH_FACTOR__f;
locomotion.m_lookAutoLevelX = false;
locomotion.m_lookAutoLevelY = false;
locomotion.LookOrder = Engine.Vector2.Zero;
body.Rotation = Engine.Quaternion.CreateFromAxisAngle(Engine.Vector3.UnitY, __YAW__f);
locomotion.LookAngles = new Engine.Vector2(0f, __PITCH__f);

return string.Format(
    System.Globalization.CultureInfo.InvariantCulture,
    "id={0};yawPitch={1:R},{2:R};crouch={3}",
    body.Entity.Id,
    body.Rotation.ToYawPitchRoll().X,
    locomotion.LookAngles.Y,
    body.IsCrouching);
