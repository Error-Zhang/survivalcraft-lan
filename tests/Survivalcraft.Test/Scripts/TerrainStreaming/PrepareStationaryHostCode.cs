Game.ComponentBody body = Game.GameManager.Project?.FindSubsystem<Game.SubsystemPlayers>()?.MainPlayer?.ComponentBody;
if (body == null) {
    return false;
}

// 保留水平位置，避开出生点附近的船、水流和实体碰撞。
body.ParentBody = null;
body.DisabledPhysicalEffects |= Game.PhysicalEffects.Gravity;
body.BodyCollidable = false;
body.Position = new Engine.Vector3(body.Position.X, Game.TerrainColumn.Height + 8f, body.Position.Z);
body.Velocity = Engine.Vector3.Zero;
body.m_totalImpulse = Engine.Vector3.Zero;
body.m_directMove = Engine.Vector3.Zero;
return true;
