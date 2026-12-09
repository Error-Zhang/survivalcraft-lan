using Engine;
using static Game.ComponentPlayer;

namespace Game.Gameplay {
    internal sealed class ReplicatedPlayerActions(ComponentPlayer player) {
        readonly Queue<INetworkAction> m_pending = new();
        DigEventItem m_dig;
        AimEventItem m_aim;

        ComponentMiner Miner => player.ComponentMiner;

        internal void Enqueue(INetworkAction request) => m_pending.Enqueue(request);

        internal void Update(bool hammerStunned) {
            bool remotePlayer = !player.PlayerData.IsMainPlayer;
            bool authoritative = NetworkManager.IsServerRunning;
            if (hammerStunned && remotePlayer) {
                CancelContinuousActions();
            }

            bool updatedDig = false;
            bool updatedAim = false;
            int count = m_pending.Count;
            for (int i = 0; i < count; i++) {
                INetworkAction request = m_pending.Dequeue();
                if (request is SelectSlotRequest selection) {
                    if (ReferenceEquals(Miner.Inventory, selection.Inventory)) {
                        selection.Inventory.ActiveSlotIndex = selection.Slot;
                    }
                    continue;
                }
                if (hammerStunned && request is not HammerRequest { Action: HammerChargeAction.Cancel }) {
                    continue;
                }
                switch (request) {
                    case HitEventItem hit:
                        ApplyHit(hit);
                        break;
                    case DigEventItem dig when remotePlayer:
                        m_dig = dig;
                        ApplyDig(dig);
                        updatedDig = true;
                        break;
                    case AimEventItem aim when remotePlayer:
                        m_aim = aim;
                        ApplyAim(aim);
                        updatedAim = true;
                        break;
                    case InteractEventItem interaction when remotePlayer:
                        ApplyInteraction(interaction);
                        break;
                    case EatRequest eat when remotePlayer:
                        if (!authoritative) {
                            player.ShowNetworkEating(eat.Food);
                        }
                        else if (player.TryEatNetworkFood(eat.Slot, eat.Food, eat.Direction)) {
                            eat.OnAccepted?.Invoke(Miner.Inventory);
                        }
                        break;
                    case HammerRequest hammer when remotePlayer:
                        float charge = hammer.Charge;
                        if (player.ApplyNetworkHammerCharge(hammer.Action, hammer.Direction, ref charge, authoritative)) {
                            hammer.OnAccepted?.Invoke(charge);
                        }
                        break;
                    case DropRequest when remotePlayer && authoritative:
                        player.DoDrop();
                        break;
                    case PickBlockRequest pick when remotePlayer && authoritative:
                        ApplyPickBlock(pick);
                        break;
                }
            }

            if (remotePlayer && !updatedDig && m_dig.digEvent == DigEvent.Start) {
                ApplyDig(m_dig);
            }
            if (remotePlayer && !updatedAim && m_aim.aimEvent == AimEvent.InProgress) {
                ApplyAim(m_aim);
            }
        }

        void CancelContinuousActions() {
            if (m_aim.NetAim is Ray3 ray) {
                Miner.Aim(ray, AimState.Cancelled);
            }
            m_dig = default;
            m_aim = default;
            Miner.DigCellFace = null;
            Miner.m_digProgress = 0f;
            Miner.EndNetworkDigVisual();
        }

        void ApplyPickBlock(PickBlockRequest request) {
            float lengthSquared = request.Direction.LengthSquared();
            if (player.m_subsystemGameInfo.WorldSettings.Rules.GameMode != GameMode.Creative
                || Miner.Inventory == null || !float.IsFinite(lengthSquared) || lengthSquared < 1E-06f) {
                return;
            }
            Ray3 ray = new(player.ComponentCreatureModel.EyePosition, Vector3.Normalize(request.Direction));
            if (player.TryPickBlock(ray, out _, displayFeedback: false, preferredSlotIndex: request.Slot)) {
                request.OnAccepted?.Invoke(Miner.Inventory);
            }
        }

        void ApplyHit(HitEventItem request) {
            player.ComponentCreatureModel.Update(0f);
            if (!NetworkManager.IsServerRunning) {
                Miner.Poke(false);
                return;
            }
            Vector3 direction = request.HitDirection;
            if (direction.LengthSquared() < 1E-06f) {
                direction = Miner.ComponentCreature.ComponentBody.Matrix.Forward;
            }
            direction = Vector3.Normalize(direction);
            player.Project.FindEntity(request.BodyId, entity => {
                if (entity.FindComponent<ComponentBody>() is ComponentBody body) {
                    Miner.Hit(body, request.HitPosition, direction);
                }
            });
        }

        void ApplyDig(DigEventItem request) {
            if (request.digEvent is DigEvent.Start or DigEvent.End && NetworkManager.IsServerRunning && request.NetDigRay is Ray3 ray) {
                TerrainRaycastResult? hit = request.HasDigTarget
                    ? BuildNetworkTargetRaycast(ray, request.NetDigRaycast, request.DigTarget, request.DigOldValue, request.DigExpectedValue)
                    : RaycastAuthoritativeTerrain(ray, RaycastMode.Digging);
                if (hit.HasValue) {
                    Miner.Dig(hit.Value, forceComplete: request.digEvent == DigEvent.End);
                }
            }
            else if (request.digEvent == DigEvent.Start && !NetworkManager.IsServerRunning && request.HasDigTarget) {
                CellFace target = request.DigTarget;
                long cellValue = player.m_subsystemTerrain.Terrain.GetCellValue(target.X, target.Y, target.Z);
                if (Terrain.ExtractContents(cellValue) == BuiltInBlocks.Air) {
                    cellValue = request.DigOldValue;
                }
                Miner.BeginNetworkDigVisual(target, cellValue);
            }

            if (request.digEvent is DigEvent.Cancel or DigEvent.End) {
                m_dig = default;
                Miner.DigCellFace = null;
                if (request.digEvent == DigEvent.Cancel) {
                    Miner.m_digProgress = 0f;
                }
            }
            if (request.digEvent is DigEvent.Cancel or DigEvent.End or DigEvent.None) {
                Miner.EndNetworkDigVisual();
            }
        }

        void ApplyAim(AimEventItem request) {
            switch (request.aimEvent) {
                case AimEvent.InProgress:
                    if (request.NetAim is Ray3 aiming) {
                        Miner.Aim(aiming, AimState.InProgress);
                    }
                    break;
                case AimEvent.Cancel:
                    if (request.NetAim is Ray3 cancelled) {
                        Miner.Aim(cancelled, AimState.Cancelled);
                    }
                    m_aim = default;
                    break;
                case AimEvent.Complete:
                    if (request.NetAim is Ray3 completed) {
                        Miner.Aim(completed, AimState.Completed);
                    }
                    player.m_isAimBlocked = false;
                    m_aim = default;
                    break;
            }
        }

        void ApplyInteraction(InteractEventItem request) {
            if (request.interactEvent != InteractEvent.Start) {
                return;
            }
            if (NetworkManager.IsServerRunning) {
                Vector3 direction = request.NetInteractRay.Direction == Vector3.Zero
                    ? player.ComponentBody.Matrix.Forward
                    : request.NetInteractRay.Direction;
                TerrainRaycastResult? hit = null;
                if (request.action is InteractAction.Interact or InteractAction.Place
                    && request.NetPlaceRaycast is TerrainRaycastResult requestedTarget) {
                    hit = BuildNetworkTargetRaycast(request.NetInteractRay, requestedTarget, requestedTarget.CellFace, 0);
                }
                BlockInteractionTarget target = new(new Ray3(player.ComponentCreatureModel.EyePosition, direction), hit, null);
                bool handled = target.Execute(Miner, request.action);
                if (request.action == InteractAction.Place) {
                    ModsManager.HookAction("OnNetworkPlayerPlace", loader => loader.OnNetworkPlayerPlace(player, request, handled));
                }
            }
            else if (request.action != InteractAction.None) {
                Miner.Poke(false);
            }
        }

        TerrainRaycastResult? RaycastAuthoritativeTerrain(Ray3 requestedRay, RaycastMode mode) {
            Vector3 direction = requestedRay.Direction == Vector3.Zero ? player.ComponentBody.Matrix.Forward : requestedRay.Direction;
            return Miner.Raycast<TerrainRaycastResult>(new Ray3(player.ComponentCreatureModel.EyePosition, direction), mode);
        }

        TerrainRaycastResult? BuildNetworkTargetRaycast(
            Ray3? requestedRay,
            TerrainRaycastResult? requestedRaycast,
            CellFace target,
            long expectedOldValue,
            long expectedNewValue = -1
        ) {
            Vector3 eyePosition = player.ComponentCreatureModel.EyePosition;
            PlayerInteractionSettings settings = Miner.RuntimeServices.InteractionSettings;
            float reach = player.m_subsystemGameInfo.WorldSettings.Rules.GameMode == GameMode.Creative ? settings.CreativeReach : 5f;
            reach = Math.Min(reach, settings.VisibilityRange);
            Vector3 targetCenter = target.GetFaceCenter();
            float reportedDistance = requestedRaycast.HasValue
                ? requestedRaycast.Value.Distance
                : Vector3.Distance(eyePosition, targetCenter);
            if (reportedDistance > reach + 1f
                || Vector3.DistanceSquared(eyePosition, targetCenter) > (reach + 2f) * (reach + 2f)) {
                return null;
            }

            long value = player.m_subsystemTerrain.Terrain.GetCellValue(target.X, target.Y, target.Z);
            if (Terrain.ExtractContents(value) == BuiltInBlocks.Air
                || expectedOldValue != 0
                && Terrain.ExtractContents(value) != Terrain.ExtractContents(expectedOldValue)) {
                return null;
            }

            Vector3 direction = requestedRay?.Direction ?? player.ComponentBody.Matrix.Forward;
            if (direction == Vector3.Zero) {
                direction = player.ComponentBody.Matrix.Forward;
            }

            TerrainRaycastResult result = requestedRaycast ?? default;
            result.Ray = new Ray3(eyePosition, Vector3.Normalize(direction));
            result.Value = value;
            result.CellFace = target;
            result.Distance = Vector3.Distance(eyePosition, targetCenter);

            if (expectedNewValue >= 0
                && (!Miner.TryGetDigOperation(
                    result,
                    out BlockPlacementData authoritativeDigValue,
                    out _
                )
                || Terrain.ExtractContents(authoritativeDigValue.Value) != Terrain.ExtractContents(expectedNewValue))) {
                return null;
            }
            return result;
        }
    }
}
