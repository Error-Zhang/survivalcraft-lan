using System;
using System.Collections.Generic;
using System.Threading;
using System.Reflection;
using Engine;
using Engine.Input;
using Game;
using HarmonyLib;

namespace Survivalcraft.TestAutomation {
    public static class InputHijackState {
        private static readonly FieldInfo MouseMovementField =
            AccessTools.Field(typeof(Mouse), "<MouseMovement>k__BackingField");

        static readonly AsyncLocal<bool> s_injectedInput = new();

        internal static bool IsInjectingInput {
            get => s_injectedInput.Value;
            set => s_injectedInput.Value = value;
        }

        public static Point2? QueuedMouseMovement { get; set; }

        public static Vector3 HeldMoveInput { get; private set; }

        public static int HeldMoveInputEndFrame { get; private set; } = -1;

        public static Ray3? QueuedInteractRay { get; private set; }

        public static Ray3? QueuedHitRay { get; private set; }

        public static Ray3? HeldDigRay { get; private set; }

        public static int HeldDigRayEndFrame { get; private set; } = -1;

        public static Ray3? HeldAimRay { get; private set; }

        public static int HeldAimRayEndFrame { get; private set; } = -1;

        public static bool QueuedDrop { get; private set; }

        public static void SetMouseMovement(Point2 movement) {
            MouseMovementField.SetValue(null, movement);
        }

        public static void HoldMoveInput(Vector3 move, int frameCount) {
            HeldMoveInput = move;
            HeldMoveInputEndFrame = Time.FrameIndex + Math.Max(1, frameCount);
        }

        public static void QueueInteractRay(Ray3 ray) {
            QueuedInteractRay = ray;
        }

        public static void QueueHitRay(Ray3 ray) {
            QueuedHitRay = ray;
        }

        public static void HoldDigRay(Ray3 ray, int frameCount) {
            HeldDigRay = ray;
            HeldDigRayEndFrame = Time.FrameIndex + Math.Max(1, frameCount);
        }

        public static void HoldAimRay(Ray3 ray, int frameCount) {
            HeldAimRay = ray;
            HeldAimRayEndFrame = Time.FrameIndex + Math.Max(1, frameCount);
        }

        public static void QueueDrop() {
            QueuedDrop = true;
        }

        public static bool TryGetHeldMoveInput(out Vector3 move) {
            if (Time.FrameIndex < HeldMoveInputEndFrame) {
                move = HeldMoveInput;
                return true;
            }

            move = Vector3.Zero;
            return false;
        }

        public static bool TryConsumeInteractRay(out Ray3 ray) {
            if (QueuedInteractRay.HasValue) {
                ray = QueuedInteractRay.Value;
                QueuedInteractRay = null;
                return true;
            }

            ray = default;
            return false;
        }

        public static bool TryConsumeHitRay(out Ray3 ray) {
            if (QueuedHitRay.HasValue) {
                ray = QueuedHitRay.Value;
                QueuedHitRay = null;
                return true;
            }

            ray = default;
            return false;
        }

        public static bool TryGetHeldDigRay(out Ray3 ray) {
            if (HeldDigRay.HasValue && Time.FrameIndex < HeldDigRayEndFrame) {
                ray = HeldDigRay.Value;
                return true;
            }

            HeldDigRay = null;
            ray = default;
            return false;
        }

        public static bool TryGetHeldAimRay(out Ray3 ray) {
            if (HeldAimRay.HasValue && Time.FrameIndex < HeldAimRayEndFrame) {
                ray = HeldAimRay.Value;
                return true;
            }

            HeldAimRay = null;
            ray = default;
            return false;
        }

        public static bool TryConsumeDrop() {
            if (!QueuedDrop) {
                return false;
            }

            QueuedDrop = false;
            return true;
        }
    }

    // 在共享输入入口屏蔽物理输入，保留自动化命令主动注入的事件。
    [HarmonyPatch]
    public static class HardwareInputPatch {
        static IEnumerable<MethodBase> TargetMethods() {
            yield return AccessTools.Method(typeof(Keyboard), nameof(Keyboard.ProcessKeyDown))!;
            yield return AccessTools.Method(typeof(Keyboard), nameof(Keyboard.ProcessKeyUp))!;
            yield return AccessTools.Method(typeof(Mouse), nameof(Mouse.ProcessMouseMove))!;
            yield return AccessTools.Method(typeof(Mouse), nameof(Mouse.ProcessMouseDown))!;
            yield return AccessTools.Method(typeof(Mouse), nameof(Mouse.ProcessMouseUp))!;
        }

        static bool Prefix() => InputHijackState.IsInjectingInput;
    }

    // 4. Intercept relative mouse movement computed during the frame
    [HarmonyPatch(typeof(Mouse), "BeforeFrame")]
    public static class Mouse_BeforeFrame_Patch {
        public static void Postfix() {
            Point2 mouseMovement = InputHijackState.QueuedMouseMovement ?? Point2.Zero;
            InputHijackState.QueuedMouseMovement = null;
            InputHijackState.SetMouseMovement(mouseMovement);
        }
    }

    [HarmonyPatch(typeof(ComponentInput), "Update")]
    public static class ComponentInput_Update_Patch {
        public static void Postfix(ComponentInput __instance) {
            if (__instance.m_componentPlayer?.PlayerData?.IsMainPlayer != true) {
                return;
            }

            if (InputHijackState.TryGetHeldMoveInput(out Vector3 move)) {
                __instance.m_playerInput.Move = move;
                __instance.m_playerInput.CrouchMove = move;
                __instance.m_playerInput.CameraMove = move;
                __instance.m_playerInput.CameraCrouchMove = move;
            }

            if (InputHijackState.TryConsumeInteractRay(out Ray3 interactRay)) {
                __instance.m_playerInput.Interact = interactRay;
            }
            if (InputHijackState.TryConsumeHitRay(out Ray3 hitRay)) {
                __instance.m_playerInput.Hit = hitRay;
            }
            if (InputHijackState.TryGetHeldDigRay(out Ray3 digRay)) {
                __instance.m_playerInput.Dig = digRay;
            }
            if (InputHijackState.TryGetHeldAimRay(out Ray3 aimRay)) {
                __instance.m_playerInput.Aim = aimRay;
            }
            if (InputHijackState.TryConsumeDrop()) {
                __instance.m_playerInput.Drop = true;
            }
        }
    }
}