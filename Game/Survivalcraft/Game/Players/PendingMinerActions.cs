using Engine;
using PendingAction = Game.ComponentMiner.PendingAction;

namespace Game.Gameplay {
    internal sealed class PendingMinerActions {
        PendingAction m_required;
        PendingAction m_pending;

        public bool HasPending => m_pending != PendingAction.None;
        public MinerAttackTarget Attack { get; private set; }
        public TerrainRaycastResult Placement { get; private set; }
        public Ray3 UseRay { get; private set; }
        public BlockInteractionTarget Interaction { get; private set; }
        public Ray3? AimRay { get; private set; }

        public bool Requires(PendingAction action) => (m_required & action) != PendingAction.None;
        public void Require(PendingAction action) => m_required |= action;
        public void Unrequire(PendingAction action) => m_required &= ~action;
        public bool Contains(PendingAction action) => (m_pending & action) != PendingAction.None;
        public void Clear(PendingAction action) {
            m_pending &= ~action;
            if ((action & PendingAction.Attack) != 0) {
                Attack = default;
            }
            if ((action & PendingAction.Place) != 0) {
                Placement = default;
            }
            if ((action & PendingAction.Use) != 0) {
                UseRay = default;
            }
            if ((action & PendingAction.Interact) != 0) {
                Interaction = default;
            }
            if ((action & PendingAction.Aim) != 0) {
                AimRay = null;
            }
        }

        public void ClearAll() => Clear(m_pending);

        public bool TryConsume(PendingAction action) {
            if (!Contains(action)) {
                return false;
            }
            Clear(action);
            return true;
        }

        public void DeferAttack(ComponentBody body, Vector3 point, Vector3 direction) {
            Attack = new(body, point, direction);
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
            Interaction = new(null, target, null);
            m_pending |= PendingAction.Interact;
        }

        public void DeferInteraction(MovingBlocksRaycastResult target) {
            Interaction = new(null, null, target);
            m_pending |= PendingAction.Interact;
        }

        public void DeferAim(Ray3 ray) {
            AimRay = ray;
            m_pending |= PendingAction.Aim;
        }
    }
}
