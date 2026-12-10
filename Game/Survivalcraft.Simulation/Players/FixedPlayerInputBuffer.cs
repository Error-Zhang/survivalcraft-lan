using Engine;

namespace Survivalcraft.Simulation.Players;

[Flags]
enum FixedPlayerInputActions {
    None = 0,
    Jump = 1,
    ToggleCrouch = 2,
    ToggleCreativeFly = 4,
    ToggleMount = 8
}

readonly record struct FixedPlayerInput(
    Vector3 Move,
    Vector3 CrouchMove,
    bool Sprint,
    Vector2 LookDelta,
    Vector3 VrMove,
    Vector2? VrLook,
    FixedPlayerInputActions Actions
);

sealed class FixedPlayerInputBuffer {
    Queue<FixedPlayerInputActions> m_actionFrames;
    Vector3 m_move;
    Vector3 m_crouchMove;
    bool m_sprint;
    Vector2 m_lookDelta;
    Vector3 m_vrMove;
    float m_vrYawDelta;
    float? m_vrPitch;

    public void Publish(in PlayerInput input, float frameDuration) {
        m_move = input.Move;
        m_crouchMove = input.CrouchMove;
        m_sprint = input.Sprint;
        m_lookDelta += input.Look * frameDuration;
        m_vrMove += input.VrMove ?? Vector3.Zero;
        if (input.VrLook is Vector2 vrLook) {
            m_vrYawDelta += vrLook.X;
            m_vrPitch = vrLook.Y;
        }
        else {
            m_vrYawDelta = 0f;
            m_vrPitch = null;
        }

        FixedPlayerInputActions actions = FixedPlayerInputActions.None;
        if (input.Jump) actions |= FixedPlayerInputActions.Jump;
        if (input.ToggleCrouch) actions |= FixedPlayerInputActions.ToggleCrouch;
        if (input.ToggleCreativeFly) actions |= FixedPlayerInputActions.ToggleCreativeFly;
        if (input.ToggleMount) actions |= FixedPlayerInputActions.ToggleMount;
        if (actions != FixedPlayerInputActions.None) {
            (m_actionFrames ??= new()).Enqueue(actions);
        }
    }

    public FixedPlayerInput Consume() {
        FixedPlayerInputActions actions = FixedPlayerInputActions.None;
        m_actionFrames?.TryDequeue(out actions);
        Vector2? vrLook = m_vrPitch.HasValue ? new Vector2(m_vrYawDelta, m_vrPitch.Value) : null;
        FixedPlayerInput input = new(m_move, m_crouchMove, m_sprint, m_lookDelta, m_vrMove, vrLook, actions);
        m_lookDelta = Vector2.Zero;
        m_vrMove = Vector3.Zero;
        m_vrYawDelta = 0f;
        return input;
    }

    public void Clear() {
        m_actionFrames?.Clear();
        m_move = Vector3.Zero;
        m_crouchMove = Vector3.Zero;
        m_sprint = false;
        m_lookDelta = Vector2.Zero;
        m_vrMove = Vector3.Zero;
        m_vrYawDelta = 0f;
        m_vrPitch = null;
    }
}
