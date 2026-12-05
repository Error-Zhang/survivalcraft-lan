using Engine;
using PendingAction = Game.ComponentMiner.PendingAction;

namespace Game {
    internal sealed class PendingMinerActions {
        PendingAction m_required;
        PendingAction m_pending;

        public bool HasPending => m_pending != PendingAction.None;
        public (ComponentBody Body, Vector3 Point, Vector3 Direction) Attack { get; private set; }
        public TerrainRaycastResult Placement { get; private set; }
        public Ray3 UseRay { get; private set; }
        public TerrainRaycastResult TerrainTarget { get; private set; }
        public MovingBlocksRaycastResult? MovingTarget { get; private set; }
        public Ray3? AimRay { get; private set; }

        public bool Requires(PendingAction action) => (m_required & action) != PendingAction.None;
        public void Require(PendingAction action) => m_required |= action;
        public void Unrequire(PendingAction action) => m_required &= ~action;
        public bool Contains(PendingAction action) => (m_pending & action) != PendingAction.None;
        public void Clear(PendingAction action) => m_pending &= ~action;
        public void ClearAll() => m_pending = PendingAction.None;
        public void ClearAimRay() => AimRay = null;

        public void DeferAttack(ComponentBody body, Vector3 point, Vector3 direction) {
            Attack = (body, point, direction);
            m_pending |= PendingAction.Attack;
        }

        public void DeferPlacement(TerrainRaycastResult target) {
            Placement = target;
            m_pending |= PendingAction.Place;
        }

        public void DeferUse(Ray3 ray) {
            UseRay = ray;
            m_pending |= PendingAction.Use;
        }

        public void DeferInteraction(TerrainRaycastResult target) {
            TerrainTarget = target;
            MovingTarget = null;
            m_pending |= PendingAction.Interact;
        }

        public void DeferInteraction(MovingBlocksRaycastResult target) {
            MovingTarget = target;
            m_pending |= PendingAction.Interact;
        }

        public void DeferAim(Ray3 ray) {
            AimRay = ray;
            m_pending |= PendingAction.Aim;
        }
    }
}
