namespace Engine;

public class StateMachine {
    public sealed class State(string name, Action enter, Action update, Action leave) {
        public string Name { get; } = name;
        public Action Enter { get; } = enter;
        public Action Update { get; } = update;
        public Action Leave { get; } = leave;
    }

    const int MaxTransitionsPerRequest = 1024;
    readonly Dictionary<string, State> m_states = new(StringComparer.Ordinal);
    Queue<State> m_pending;
    State m_current;
    State m_previous;
    bool m_transitioning;
    bool m_updating;

    public string PreviousState => m_previous?.Name;

    public string CurrentState => m_current?.Name;

    public event Action<string> OnTransitionTo;

    public void AddState(string name, Action enter, Action update, Action leave) {
        ArgumentException.ThrowIfNullOrEmpty(name);
        m_states.Add(name, new State(name, enter, update, leave));
    }

    public void TransitionTo(string stateName) {
        State target = FindState(stateName);
        if (m_transitioning) {
            // 回调可以请求下一次转换，当前转换完成后再按顺序执行。
            (m_pending ??= new Queue<State>()).Enqueue(target);
            return;
        }

        m_transitioning = true;
        try {
            int transitions = 0;
            do {
                if (target == m_current) {
                    continue;
                }
                // 循环的进入或退出回调不能无限占用更新线程。
                if (++transitions > MaxTransitionsPerRequest) {
                    throw new InvalidOperationException("State transitions did not settle.");
                }
                m_current?.Leave?.Invoke();
                m_previous = m_current;
                m_current = target;
                target?.Enter?.Invoke();
                OnTransitionTo?.Invoke(target?.Name);
            } while (m_pending?.TryDequeue(out target) == true);
        }
        finally {
            m_pending?.Clear();
            m_transitioning = false;
        }
    }

    public virtual void Update() {
        // 回调不能在一次更新或状态转换尚未完成时插入新的更新。
        if (m_transitioning || m_updating || m_current?.Update is not Action update) {
            return;
        }

        m_updating = true;
        try {
            update();
        }
        finally {
            m_updating = false;
        }
    }

    public State FindState(string name) {
        if (string.IsNullOrEmpty(name)) {
            return null;
        }
        return m_states.TryGetValue(name, out State state)
            ? state
            : throw new InvalidOperationException($"State \"{name}\" not found.");
    }
}
