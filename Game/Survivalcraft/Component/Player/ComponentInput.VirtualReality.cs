using Engine;
using Engine.Input;

namespace Game {
    public partial class ComponentInput {
        TerrainRaycastResult? m_vrTeleportLandingHit;

        public virtual Ray3? CalculateVrHandRay() {
            if (VrManager.IsControllerPresent(VrController.Right)) {
                Camera activeCamera = m_componentPlayer.GameWidget.ActiveCamera;
                Matrix matrix = VrManager.HmdMatrixInverted
                    * Matrix.CreateWorld(activeCamera.ViewPosition, activeCamera.ViewDirection, activeCamera.ViewUp);
                Matrix matrix2 = VrManager.GetControllerMatrix(VrController.Right) * matrix;
                return new Ray3(matrix2.Translation + matrix2.Forward * 0.078125f, matrix2.Forward);
            }
            return null;
        }

        public virtual void UpdateInputFromVrControllers(WidgetInput input) {
            if (!IsControlledByVr) {
                return;
            }
            IsControlledByTouch = false;
            // HMD head tracking always runs regardless of modal/dialog state
            Vector3 hmdMatrixYpr = VrManager.HmdMatrixYpr;
            Vector3 hmdLastMatrixYpr = VrManager.HmdLastMatrixYpr;
            Vector3 vector2 = hmdMatrixYpr - hmdLastMatrixYpr;
            if (m_componentPlayer.GameWidget.ActiveCamera is FppCamera) {
                m_playerInput.VrLook = new Vector2(vector2.X, hmdMatrixYpr.Y);
            }
            if (m_componentGui.ModalPanelWidget != null
                || HasOpenDialogs) {
                if (!input.IsVrCursorVisible) {
                    input.IsVrCursorVisible = true;
                }
            }
            else {
                input.IsVrCursorVisible = false;
                float num = MathF.Pow(1.4f, 10f * (SettingsManager.MoveSensitivity - 0.5f));
                float num2 = MathF.Pow(1.4f, 10f * (SettingsManager.LookSensitivity - 0.5f));
                float num3 = Math.Clamp(m_subsystemTime.GameTimeDelta, 0f, 0.1f);
                Vector2 v = Vector2.Normalize(m_componentPlayer.ComponentBody.Matrix.Right.XZ);
                Vector2 v2 = Vector2.Normalize(m_componentPlayer.ComponentBody.Matrix.Forward.XZ);
                Vector2 vrStickPosition = input.GetVrStickPosition(VrController.Left, 0.2f);
                Vector2 vrStickPosition2 = input.GetVrStickPosition(VrController.Right, 0.2f);
                Matrix m = VrManager.HmdMatrixInverted.OrientationMatrix * m_componentPlayer.ComponentCreatureModel.EyeRotation.ToMatrix();
                Vector2 xZ = Vector3.TransformNormal(new Vector3(VrManager.WalkingVelocity.X, 0f, VrManager.WalkingVelocity.Y), m).XZ;
                Vector3 value = Vector3.TransformNormal(new Vector3(VrManager.HeadMove.X, 0f, VrManager.HeadMove.Y), m);
                Vector3 zero = Vector3.Zero;
                if (m_componentPlayer.GameWidget.ActiveCamera is FppCamera) {
                    zero += 0.5f * new Vector3(Vector2.Dot(xZ, v), 0f, Vector2.Dot(xZ, v2));
                }
                zero += new Vector3(2f * vrStickPosition.X, 2f * vrStickPosition2.Y, 2f * vrStickPosition.Y);
                // Teleport mode: suppress left stick forward/strafe
                // (but force Smooth when on ladder or mounted — teleport makes no sense there)
                bool isTeleportMode = SettingsManager.VrMoveControlMode == VrMoveControlMode.Teleport
                    && !m_componentPlayer.ComponentLocomotion.LadderValue.HasValue
                    && m_componentPlayer.ComponentRider.Mount == null;
                if (isTeleportMode) {
                    zero.X -= 2f * vrStickPosition.X;
                    // Only suppress forward, allow backward smooth movement
                    if (vrStickPosition.Y > 0f)
                        zero.Z -= 2f * vrStickPosition.Y;
                }
                m_playerInput.Move += zero;
                m_playerInput.CrouchMove += zero;
                m_playerInput.VrMove = value;
                TouchInput? touchInput = VrManager.GetTouchInput(VrController.Left);
                // Jump: special handling for Trackpad (tap gesture) vs other buttons
                var (jumpCtrl, jumpBtn) = SettingsManager.GetVrMapping("VrJump");
                if (jumpBtn == VrControllerButton.Trackpad) {
                    // Only check the controller specified by the user's mapping
                    TouchInput? jumpTouch = jumpCtrl == VrController.Right
                        ? VrManager.GetTouchInput(VrController.Right)
                        : touchInput;
                    if (jumpTouch.HasValue && num3 > 0f && jumpTouch.Value.InputType == TouchInputType.Tap)
                        m_playerInput.Jump = true;
                }
                else if (jumpBtn != VrControllerButton.Null) {
                    m_playerInput.Jump |= VrManager.IsButtonDownOnce(jumpCtrl, jumpBtn);
                }
                // Touchpad move gestures remain for movement (analog, not remappable)
                // Ignore touchpad when stick is active (dual-input controllers)
                bool leftStickActive = vrStickPosition.LengthSquared() > 0.04f;
                if (touchInput.HasValue
                    && num3 > 0f
                    && !leftStickActive) {
                    if (touchInput.Value.InputType == TouchInputType.Move) {
                        if (isTeleportMode) {
                            // Teleport mode: allow backward touchpad movement, suppress forward/sideways
                            if (touchInput.Value.Move.Y < 0f) {
                                Vector2 move = touchInput.Value.Move;
                                Vector2 vector = 10f * num / num3 * new Vector2(0.5f) * move * MathF.Pow(move.LengthSquared(), 0.175f);
                                m_playerInput.CrouchMove.X += vector.X;
                                m_playerInput.CrouchMove.Z += vector.Y;
                                m_playerInput.Move.Z += ProcessInputValue(touchInput.Value.TotalMoveLimited.Y, 0.1f, 1f);
                            }
                        }
                        else {
                            Vector2 move = touchInput.Value.Move;
                            Vector2 vector = 10f * num / num3 * new Vector2(0.5f) * move * MathF.Pow(move.LengthSquared(), 0.175f);
                            m_playerInput.CrouchMove.X += vector.X;
                            m_playerInput.CrouchMove.Z += vector.Y;
                            m_playerInput.Move.X += ProcessInputValue(touchInput.Value.TotalMoveLimited.X, 0.1f, 1f);
                            m_playerInput.Move.Z += ProcessInputValue(touchInput.Value.TotalMoveLimited.Y, 0.1f, 1f);
                        }
                    }
                }
                if (SettingsManager.VrLookControlMode == VrLookControlMode.Smooth) {
                    m_playerInput.Look += 0.5f * vrStickPosition2 * MathF.Pow(vrStickPosition2.LengthSquared(), 0.25f);
                }
                TouchInput? touchInput2 = VrManager.GetTouchInput(VrController.Right);
                Vector2 zero2 = Vector2.Zero;
                if (touchInput2.HasValue) {
                    if (touchInput2.Value.InputType == TouchInputType.Move) {
                        zero2.X = touchInput2.Value.Move.X;
                        m_playerInput.Move.Y += ProcessInputValue(touchInput2.Value.TotalMoveLimited.Y, 0.1f, 1f);
                    }
                }
                // Snap turn or smooth turn for VR look
                if (SettingsManager.VrLookControlMode == VrLookControlMode.Snap) {
                    // Combine right stick X and touchpad X for snap input
                    float snapInput = vrStickPosition2.X;
                    if (touchInput2.HasValue && touchInput2.Value.InputType == TouchInputType.Move)
                        snapInput += zero2.X;
                    if (!m_vrSnapTurning) {
                        float snapAngle = 0f;
                        if (snapInput > 0.5f) snapAngle = -MathF.PI / 2f;
                        else if (snapInput < -0.5f) snapAngle = MathF.PI / 2f;
                        if (snapAngle != 0f) {
                            if (m_playerInput.VrLook.HasValue) {
                                // FppCamera: use VrLook path (body + pitch)
                                m_playerInput.VrLook = new Vector2(
                                    m_playerInput.VrLook.Value.X + snapAngle,
                                    m_playerInput.VrLook.Value.Y);
                            }
                            else if (m_componentPlayer.GameWidget.ActiveCamera.UsesMovementControls) {
                                // OrbitCamera/DebugCamera: route to camera rotation
                                VrSnapCameraRotation += snapAngle;
                            }
                            else {
                                // TppCamera/FixedCamera: route to body rotation
                                VrSnapBodyRotation += snapAngle;
                            }
                            m_vrSnapTurning = true;
                            m_vrSnapFadeTimer = 0.2f;
                        }
                    }
                    else if (MathF.Abs(snapInput) < 0.2f) {
                        m_vrSnapTurning = false;
                    }
                }
                else {
                    if (num3 > 0f) {
                        m_vrSmoothLook = Vector2.Lerp(m_vrSmoothLook, zero2, 14f * num3);
                        m_playerInput.Look += num2 / num3 * new Vector2(0.25f) * m_vrSmoothLook * MathF.Pow(m_vrSmoothLook.LengthSquared(), 0.3f);
                    }
                }
                // Update snap turn fade
                if (m_vrSnapFadeTimer > 0f) {
                    m_vrSnapFadeTimer = MathF.Max(0f, m_vrSnapFadeTimer - num3);
                    // Fade in/out: first half black, second half fade out
                    float halfFade = 0.1f;
                    if (m_vrSnapFadeTimer > halfFade)
                        VrFadeAlpha = 1f;
                    else
                        VrFadeAlpha = m_vrSnapFadeTimer / halfFade;
                }
                else {
                    VrFadeAlpha = 0f;
                }
                // Teleport mode: track left stick/touchpad, compute arc, execute on release
                if (isTeleportMode) {
                    bool touchpadMove = touchInput.HasValue && touchInput.Value.InputType == TouchInputType.Move
                        && !leftStickActive; // Ignore touchpad when stick is active
                    // Activation threshold (high) vs hold threshold (low) — hysteresis
                    bool stickForward = vrStickPosition.Y >= 0f && vrStickPosition.LengthSquared() > 0.25f;
                    bool touchpadForward = touchpadMove && touchInput.Value.Move.Y >= 0f;
                    bool stickHeld = vrStickPosition.Y >= 0f && vrStickPosition.LengthSquared() > 0.04f;
                    // Suppress activation after backward until fully centered (prevents touchpad dual-report from triggering)
                    if (vrStickPosition.Y < 0f && vrStickPosition.LengthSquared() > 0.04f) {
                        m_vrTeleportSuppressAfterBackward = true;
                    }
                    if (vrStickPosition.LengthSquared() < 0.01f) {
                        m_vrTeleportSuppressAfterBackward = false;
                    }

                    if ((stickForward || touchpadForward) && !m_vrTeleportStickActive && !m_vrTeleportSuppressAfterBackward) {
                        m_vrTeleportStickActive = true;
                    }
                    if (m_vrTeleportStickActive) {
                        if (stickHeld || touchpadForward) {
                            ComputeTeleportArc();
                        }
                        else if (vrStickPosition.LengthSquared() < 0.04f && !touchpadMove) {
                            // Stick returned to center — execute teleport if valid
                            m_vrTeleportStickActive = false;
                            if (m_vrTeleportValid && m_vrTeleportTarget.HasValue) {
                                ExecuteTeleport(m_vrTeleportTarget.Value);
                            }
                            m_vrTeleportArcPoints.Clear();
                            m_vrTeleportTarget = null;
                            m_vrTeleportValid = false;
                        }
                        else {
                            // Stick pulled backward — cancel teleport without executing
                            m_vrTeleportStickActive = false;
                            m_vrTeleportArcPoints.Clear();
                            m_vrTeleportTarget = null;
                            m_vrTeleportValid = false;
                        }
                    }
                }
                else {
                    m_vrTeleportArcPoints.Clear();
                    m_vrTeleportTarget = null;
                    m_vrTeleportValid = false;
                    m_vrTeleportStickActive = false;
                    m_vrTeleportSuppressAfterBackward = false;
                }
                if (VrManager.IsControllerPresent(VrController.Right)) {
                    var (hitCtrl, hitBtn) = SettingsManager.GetVrMapping("VrHit");
                    var (digCtrl, digBtn) = SettingsManager.GetVrMapping("VrDig");
                    var (aimCtrl, aimBtn) = SettingsManager.GetVrMapping("VrAim");
                    var (interactCtrl, interactBtn) = SettingsManager.GetVrMapping("VrInteract");
                    if (digBtn != VrControllerButton.Null)
                        m_playerInput.Dig = VrManager.IsButtonDown(digCtrl, digBtn)
                            ? CalculateVrHandRay()
                            : m_playerInput.Dig;
                    if (hitBtn != VrControllerButton.Null)
                        m_playerInput.Hit = VrManager.IsButtonDownOnce(hitCtrl, hitBtn)
                            ? CalculateVrHandRay()
                            : m_playerInput.Hit;
                    if (aimBtn != VrControllerButton.Null)
                        m_playerInput.Aim = VrManager.IsButtonDown(aimCtrl, aimBtn)
                            ? CalculateVrHandRay()
                            : m_playerInput.Aim;
                    if (interactBtn != VrControllerButton.Null)
                        m_playerInput.Interact = VrManager.IsButtonDownOnce(interactCtrl, interactBtn)
                            ? CalculateVrHandRay()
                            : m_playerInput.Interact;
                }
                m_playerInput.ToggleMount |= IsVrActionDownOnce("VrToggleMount");
                m_playerInput.ToggleCrouch |= IsVrActionDownOnce("VrToggleCrouch");
                m_playerInput.EditItem |= IsVrActionDownOnce("VrEditItem");
                m_playerInput.ToggleCreativeFly |= IsVrActionDownOnce("VrToggleFly");
                if (IsVrActionDownOnce("VrScrollLeft")) {
                    m_playerInput.ScrollInventory--;
                }
                if (IsVrActionDownOnce("VrScrollRight")) {
                    m_playerInput.ScrollInventory++;
                }
                m_playerInput.Drop |= IsVrActionDownOnce("VrDrop");
                m_playerInput.SwitchCameraMode |= IsVrActionDownOnce("VrSwitchCameraMode");
            }
            if (!DialogsManager.HasDialogsOrAnimations(m_componentPlayer.GuiWidget)) {
                if (input.IsVrButtonDownOnce(VrController.Right, VrControllerButton.Menu)
                    || input.IsVrButtonDownOnce(VrController.Left, VrControllerButton.Menu)) {
                    input.Back = true;
                }
                m_playerInput.ToggleInventory |= IsVrActionDownOnce("VrToggleInventory");
                m_playerInput.ToggleClothing |= IsVrActionDownOnce("VrToggleClothing");
            }
        }

        static bool IsVrActionDown(string action) {
            var (ctrl, btn) = SettingsManager.GetVrMapping(action);
            if (btn == VrControllerButton.Null) return false;
            if (VrManager.IsButtonDown(ctrl, btn)) return true;
            if (SettingsManager.GetVrActionAlternative(action) is VrControllerButton alt)
                return VrManager.IsButtonDown(ctrl, alt);
            return false;
        }

        static bool IsVrActionDownOnce(string action) {
            var (ctrl, btn) = SettingsManager.GetVrMapping(action);
            if (btn == VrControllerButton.Null) return false;
            if (VrManager.IsButtonDownOnce(ctrl, btn)) return true;
            if (SettingsManager.GetVrActionAlternative(action) is VrControllerButton alt)
                return VrManager.IsButtonDownOnce(ctrl, alt);
            return false;
        }

        void ComputeTeleportArc() {
            m_vrTeleportTarget = null;
            m_vrTeleportValid = false;
            m_vrTeleportForceCrouch = false;
            m_vrTeleportLandingHit = null;

            // Get left controller world position and direction
            Camera activeCamera = m_componentPlayer.GameWidget.ActiveCamera;
            Matrix worldMatrix = VrManager.HmdMatrixInverted
                * Matrix.CreateWorld(activeCamera.ViewPosition, activeCamera.ViewDirection, activeCamera.ViewUp);
            Matrix controllerMatrix = VrManager.GetControllerMatrix(VrController.Left) * worldMatrix;

            m_vrTeleportHitFace = 4;
            TerrainRaycastResult? hit = TraceTeleportArc(m_subsystemTerrain, controllerMatrix.Translation, controllerMatrix.Forward,
                m_componentPlayer.ComponentLocomotion.IsCreativeFlyEnabled, m_vrTeleportArcPoints);
            if (hit is TerrainRaycastResult landingHit) {
                ValidateTeleportLanding(landingHit);
            }
        }

        internal static TerrainRaycastResult? TraceTeleportArc(SubsystemTerrain terrain, Vector3 origin, Vector3 direction,
            bool creativeFly, List<Vector3> points) {
            float initialSpeed = creativeFly ? 16f : 8f;
            int numPoints = creativeFly ? 60 : 30;
            float maxRange = creativeFly ? float.PositiveInfinity : 20f;
            const float gravity = 10f;
            const float timeStep = 0.05f;

            points.Clear();
            if (!IsTeleportGridPoint(origin)) {
                return null;
            }
            points.Add(origin);

            Vector3 velocity = direction * initialSpeed;
            Vector3 pos = origin;

            for (int i = 1; i <= numPoints; i++) {
                Vector3 newPos = pos + velocity * timeStep;
                velocity.Y -= gravity * timeStep;

                // 缺失区段会截断弧线。穿过就绪空气的线段仍可继续。
                if (!IsTeleportGridPoint(newPos) || !terrain.TryRaycastCollision(pos, newPos, out TerrainRaycastResult? hit)) {
                    return null;
                }
                if (hit is TerrainRaycastResult collision) {
                    points.Add(collision.HitPoint());
                    return collision;
                }
                points.Add(newPos);
                if (Vector3.Distance(origin, newPos) > maxRange) {
                    return null;
                }
                pos = newPos;
            }
            return null;
        }

        const double TeleportGridEnd = (double)int.MaxValue + 1d;

        static bool IsTeleportGridPoint(Vector3 point) =>
            point.X >= int.MinValue && point.X < TeleportGridEnd
            && point.Y >= int.MinValue && point.Y < TeleportGridEnd
            && point.Z >= int.MinValue && point.Z < TeleportGridEnd;

        internal static bool TryGetTeleportStance(SubsystemTerrain terrain, Vector3 target, Vector3 size, out bool forceCrouch) {
            forceCrouch = false;
            double minX = (double)target.X - size.X / 2d;
            double maxX = (double)target.X + size.X / 2d;
            double minZ = (double)target.Z - size.Z / 2d;
            double maxZ = (double)target.Z + size.Z / 2d;
            double standingTop = (double)target.Y + size.Y;
            double crouchingTop = (double)target.Y + size.Y / 2d;
            if (!(minX >= int.MinValue && maxX <= TeleportGridEnd && minX < maxX
                && minZ >= int.MinValue && maxZ <= TeleportGridEnd && minZ < maxZ
                && target.Y >= 0f && target.Y < crouchingTop && crouchingTop <= TerrainColumn.HeightMinusOne
                && double.IsFinite(standingTop))) {
                return false;
            }

            Point3 first = new((int)Math.Floor(minX), (int)MathF.Floor(target.Y), (int)Math.Floor(minZ));
            Point3 last = new((int)(Math.Ceiling(maxX) - 1d), (int)Math.Ceiling(Math.Min(standingTop, TerrainColumn.HeightMinusOne)) - 1,
                (int)(Math.Ceiling(maxZ) - 1d));
            TerrainUpdater updater = terrain.TerrainUpdater;
            Vector3 minimum = new(first.X, first.Y, first.Z);
            Vector3 maximum = new(last.X, last.Y, last.Z);
            // 大坐标下浮点包围盒无法表达相邻格，以下逐格采样保留整数坐标。
            if ((double)minimum.X == first.X && (double)minimum.Z == first.Z && (double)maximum.X == last.X && (double)maximum.Z == last.Z
                && !updater.AreCollisionSectionsLoaded(new BoundingBox(minimum, maximum))) {
                return false;
            }

            bool crouch = standingTop > TerrainColumn.HeightMinusOne;
            var blocks = terrain.RuntimeServices.BlockRegistry.Blocks;
            for (long x = first.X; x <= last.X; x++) {
                for (long z = first.Z; z <= last.Z; z++) {
                    for (int y = first.Y; y <= last.Y; y++) {
                        if (!updater.TryGetResidentCell(new Point3((int)x, y, (int)z), out long value)) {
                            return false;
                        }
                        Block block = blocks[Terrain.ExtractContents(value)];
                        if (block is LadderBlock || !block.IsCollidable_(value)) {
                            continue;
                        }
                        if (y < crouchingTop) {
                            return false;
                        }
                        crouch = true;
                    }
                }
            }
            forceCrouch = crouch;
            return true;
        }

        void ApplyTeleportResult(Vector3 target, TerrainRaycastResult landingHit) {
            if (TryGetTeleportStance(m_subsystemTerrain, target, m_componentPlayer.ComponentBody.BoxSize, out bool forceCrouch)) {
                m_vrTeleportTarget = target;
                m_vrTeleportValid = true;
                m_vrTeleportForceCrouch = forceCrouch;
                m_vrTeleportLandingHit = landingHit;
            }
        }

        void ValidateTeleportLanding(TerrainRaycastResult hit) {
            int face = hit.CellFace.Face;
            bool isCreativeFly = m_componentPlayer.ComponentLocomotion.IsCreativeFlyEnabled;
            if (face == 5
                && !isCreativeFly) {
                return;
            }
            m_vrTeleportHitFace = face;
            Block block = m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(hit.Value)];

            // Wall hit (face 0-3): only allow if creative fly or LadderBlock
            if (face >= 0 && face <= 3) {
                if (isCreativeFly || block is LadderBlock) {
                    Vector3 hitPoint = hit.HitPoint();
                    Vector3 normal = CellFace.FaceToVector3(face);
                    // Offset slightly into the space in front of the wall
                    Vector3 playerPos = hitPoint + normal * 0.5f;
                    ApplyTeleportResult(playerPos, hit);
                }
                return;
            }

            // Floor hit (face 4 = top): land above the block
            // Ceiling hit (face 5 = bottom): land below the block (fly mode)
            Vector3 landingPoint = hit.HitPoint();
            int standY = face == 5 ? hit.CellFace.Y - 1 : hit.CellFace.Y + 1;
            Vector3 target = new Vector3(landingPoint.X, standY, landingPoint.Z);
            ApplyTeleportResult(target, hit);
        }

        void ExecuteTeleport(Vector3 target) {
            if (m_componentPlayer.ComponentRider.Mount != null) return;
            if (m_componentPlayer.ComponentHealth.Health <= 0f) return;
            if (m_componentGui.ModalPanelWidget != null
                || HasOpenDialogs) return;

            ComponentBody body = m_componentPlayer.ComponentBody;
            // 松开摇杆时重新确认支撑块和当前站立空间，使用最新的蹲伏要求。
            if (m_vrTeleportLandingHit is not TerrainRaycastResult landing
                || !TryConfirmTeleportLanding(m_subsystemTerrain, landing, target, body.BoxSize, out bool forceCrouch)) {
                return;
            }
            body.Position = target;
            body.Velocity = Vector3.Zero;

            if (forceCrouch) {
                body.IsCrouching = true;
                body.CrouchFactor = 1f;
            }
            else {
                body.TargetCrouchFactor = 0f;
            }

            m_vrSnapFadeTimer = 0.2f;
        }

        internal static bool TryConfirmTeleportLanding(SubsystemTerrain terrain, TerrainRaycastResult hit, Vector3 target,
            Vector3 size, out bool forceCrouch) {
            forceCrouch = false;
            return terrain.TerrainUpdater.TryGetResidentCell(hit.CellFace.Point, out long support)
                && Terrain.ReplaceLight(support, 0) == Terrain.ReplaceLight(hit.Value, 0)
                && TryGetTeleportStance(terrain, target, size, out forceCrouch);
        }
    }
}
