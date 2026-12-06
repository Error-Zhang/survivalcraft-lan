using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [ComponentTemplate("AutoJump")]
    public class ComponentAutoJump : Component, IUpdateable {
        public SubsystemTime m_subsystemTime;

        public SubsystemTerrain m_subsystemTerrain;

        public ComponentCreature m_componentCreature;

        public double m_lastAutoJumpTime;

        public bool m_alwaysEnabled;

        public float m_jumpStrength;

        public bool m_collidedWithBody;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public virtual void Update(float dt) {
            if ((SettingsManager.AutoJump || m_alwaysEnabled)
                && m_subsystemTime.GameTime - m_lastAutoJumpTime > 0.3
                && m_componentCreature.ComponentBody.CrouchFactor == 0f) {
                Vector2? lastWalkOrder = m_componentCreature.ComponentLocomotion.LastWalkOrder;
                if (lastWalkOrder.HasValue) {
                    Vector2 vector = new(
                        m_componentCreature.ComponentBody.CollisionVelocityChange.X,
                        m_componentCreature.ComponentBody.CollisionVelocityChange.Z
                    );
                    if (vector != Vector2.Zero
                        && !m_collidedWithBody) {
                        Vector2 v = Vector2.Normalize(vector);
                        Vector3 vector2 = m_componentCreature.ComponentBody.Matrix.Right * lastWalkOrder.Value.X
                            + m_componentCreature.ComponentBody.Matrix.Forward * lastWalkOrder.Value.Y;
                        Vector2 v2 = Vector2.Normalize(new Vector2(vector2.X, vector2.Z));
                        bool flag = false;
                        Vector3 v3 = Vector3.Zero;
                        Vector3 vector3 = Vector3.Zero;
                        Vector3 vector4 = Vector3.Zero;
                        if (Vector2.Dot(v2, -v) > 0.6f) {
                            if (Vector2.Dot(v2, Vector2.UnitX) > 0.6f) {
                                v3 = m_componentCreature.ComponentBody.Position + Vector3.UnitX;
                                vector3 = v3 - Vector3.UnitZ;
                                vector4 = v3 + Vector3.UnitZ;
                                flag = true;
                            }
                            else if (Vector2.Dot(v2, -Vector2.UnitX) > 0.6f) {
                                v3 = m_componentCreature.ComponentBody.Position - Vector3.UnitX;
                                vector3 = v3 - Vector3.UnitZ;
                                vector4 = v3 + Vector3.UnitZ;
                                flag = true;
                            }
                            else if (Vector2.Dot(v2, Vector2.UnitY) > 0.6f) {
                                v3 = m_componentCreature.ComponentBody.Position + Vector3.UnitZ;
                                vector3 = v3 - Vector3.UnitX;
                                vector4 = v3 + Vector3.UnitX;
                                flag = true;
                            }
                            else if (Vector2.Dot(v2, -Vector2.UnitY) > 0.6f) {
                                v3 = m_componentCreature.ComponentBody.Position - Vector3.UnitZ;
                                vector3 = v3 - Vector3.UnitX;
                                vector4 = v3 + Vector3.UnitX;
                                flag = true;
                            }
                        }
                        if (flag) {
                            var blocks = m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks;
                            if (CanJumpOver(v3) || CanJumpOver(vector3) || CanJumpOver(vector4)) {
                                m_componentCreature.ComponentLocomotion.JumpOrder = MathUtils.Max(
                                    m_jumpStrength,
                                    m_componentCreature.ComponentLocomotion.JumpOrder
                                );
                                m_lastAutoJumpTime = m_subsystemTime.GameTime;
                            }

                            bool CanJumpOver(Vector3 position) {
                                Point3 cell = Terrain.ToCell(position);
                                long obstacleValue = m_subsystemTerrain.Terrain.GetCellValue(cell.X, cell.Y, cell.Z);
                                Block obstacle = blocks[Terrain.ExtractContents(obstacleValue)];
                                if (obstacle.Properties.Physics.NoAutoJump
                                    || !obstacle.GetIsCollidable(m_componentCreature.ComponentBody, obstacleValue)) {
                                    return false;
                                }
                                long aboveValue = m_subsystemTerrain.Terrain.GetCellValue(cell.X, cell.Y + 1, cell.Z);
                                Block above = blocks[Terrain.ExtractContents(aboveValue)];
                                return !above.GetIsCollidable(m_componentCreature.ComponentBody, aboveValue);
                            }
                        }
                    }
                }
            }
            m_collidedWithBody = false;
        }

        public override void Load(ValuesDictionary valuesDictionary, IdToEntityMap idToEntityMap) {
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_componentCreature = Entity.FindComponent<ComponentCreature>(true);
            m_alwaysEnabled = valuesDictionary.GetValue<bool>("AlwaysEnabled");
            m_jumpStrength = valuesDictionary.GetValue<float>("JumpStrength");
            // Modded player components can be loaded after AutoJump. Resolve the body
            // directly instead of relying on ComponentCreature.Load having populated
            // ComponentBody already.
            Entity.FindComponent<ComponentBody>(true).CollidedWithBody += delegate { m_collidedWithBody = true; };
        }
    }
}
