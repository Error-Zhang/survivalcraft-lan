using Engine;
using Engine.Graphics;

namespace Game {
    public sealed class HammerStunVisual : ParticleSystemBase {
        private readonly ComponentBody m_body;
        private readonly float m_duration;
        private float m_elapsed;

        private HammerStunVisual(ComponentBody body, float duration) {
            m_body = body;
            m_duration = duration;
        }

        public static void Show(ComponentBody body, float duration) {
            body.Project.FindSubsystem<SubsystemParticles>()?.AddParticleSystem(new HammerStunVisual(body, duration));
        }

        internal static Matrix GetStagger(ComponentBody body, ComponentLocomotion locomotion) {
            float elapsed = locomotion.HammerStunDuration - locomotion.HammerStunRemaining;
            float fade = MathUtils.Saturate(locomotion.HammerStunRemaining / 0.18f);
            float weight = MathUtils.Saturate(elapsed / 0.06f) * fade;
            float roll = 0.19f * MathF.Sin(elapsed * 17f) * weight;
            float pitch = -0.08f * MathF.Sin(elapsed * 12f + 0.8f) * weight;
            // Lean around the feet in the creature's own forward/right directions.
            Vector3 feet = body.Position;
            return Matrix.CreateTranslation(-feet)
                * Matrix.CreateFromAxisAngle(body.Matrix.Forward, roll)
                * Matrix.CreateFromAxisAngle(body.Matrix.Right, pitch)
                * Matrix.CreateTranslation(feet);
        }

        public override bool Simulate(float dt) {
            m_elapsed += dt;
            return m_elapsed >= m_duration || !m_body.Entity.IsAddedToProject
                || m_body.Entity.FindComponent<ComponentHealth>() is { Health: <= 0f };
        }

        public override void Draw(Camera camera) {
            if (m_elapsed >= m_duration || !m_body.Entity.IsAddedToProject
                || camera.GameWidget.IsEntityFirstPersonTarget(m_body.Entity)) {
                return;
            }
            BoundingBox box = m_body.BoundingBox;
            Vector3 center = new((box.Min.X + box.Max.X) * 0.5f, box.Max.Y + 0.2f, (box.Min.Z + box.Max.Z) * 0.5f);
            float radius = Math.Clamp(0.55f * Math.Max(box.Max.X - box.Min.X, box.Max.Z - box.Min.Z), 0.24f, 0.85f);
            float opacity = MathUtils.Saturate((m_duration - m_elapsed) / 0.12f);
            FlatBatch3D batch = SubsystemParticles.PrimitivesRenderer.FlatBatch(0, DepthStencilState.DepthRead);
            float phase = m_elapsed * 13f;
            Vector3 right = Vector3.Cross(camera.ViewDirection, Vector3.UnitY);
            right = right.LengthSquared() > 0.001f ? Vector3.Normalize(right) : Vector3.UnitX;
            Vector3 up = Vector3.Normalize(Vector3.Cross(right, camera.ViewDirection));
            for (int i = 0; i < 3; i++) {
                float angle = phase + i * (MathF.Tau / 3f);
                Vector3 star = Orbit(center, radius, angle);
                for (int j = 0; j < 5; j++) {
                    float a = angle - 0.10f * j;
                    batch.QueueLine(Orbit(center, radius, a), Orbit(center, radius, a - 0.10f),
                        new Color(255, 176, 62) * (opacity * (1f - j / 5f) * 0.65f));
                }
                Color color = new Color(255, 226, 112) * opacity;
                for (int j = 0; j < 10; j++) {
                    batch.QueueTriangle(star, StarPoint(star, right, up, j), StarPoint(star, right, up, j + 1), color);
                }
            }
        }

        private static Vector3 Orbit(Vector3 center, float radius, float angle) =>
            center + new Vector3(MathF.Cos(angle) * radius, 0.06f * MathF.Sin(2f * angle), MathF.Sin(angle) * radius);

        private static Vector3 StarPoint(Vector3 center, Vector3 right, Vector3 up, int vertex) {
            float angle = vertex * (MathF.Tau / 10f);
            float radius = vertex % 2 == 0 ? 0.095f : 0.043f;
            return center + radius * (MathF.Sin(angle) * right + MathF.Cos(angle) * up);
        }
    }
}
