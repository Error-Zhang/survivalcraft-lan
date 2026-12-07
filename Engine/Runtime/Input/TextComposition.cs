namespace Engine.Input;

public readonly record struct TextCandidates(IReadOnlyList<string> Items, int Selection, int PageSize) {
    public static TextCandidates Empty { get; } = new([], -1, 0);
}

public interface ITextCompositionBackend {
    bool Enabled { get; set; }
    TextCandidates Candidates { get; }
    event Action<string, int> CompositionChanged;
    event Action<char> CharacterEntered;
    void SetCandidateWindowPosition(Point2 position);
    void ShowSystemCandidateWindow(bool visible);
}

public static class TextComposition {
    static ITextCompositionBackend m_backend;

    public static bool IsSupported => m_backend != null;

    public static bool Enabled {
        get => m_backend?.Enabled ?? false;
        set => m_backend?.Enabled = value;
    }

    public static TextCandidates Candidates => m_backend?.Candidates ?? TextCandidates.Empty;

    public static event Action<string, int> CompositionChanged;
    public static event Action<char> CharacterEntered;

    // 窗口宿主在负责处理原生输入的线程上设置或清除后端。
    public static void SetBackend(ITextCompositionBackend backend) {
        if (m_backend == backend) {
            return;
        }
        if (m_backend != null) {
            m_backend.CompositionChanged -= OnCompositionChanged;
            m_backend.CharacterEntered -= OnCharacterEntered;
        }
        m_backend = backend;
        if (backend != null) {
            backend.CompositionChanged += OnCompositionChanged;
            backend.CharacterEntered += OnCharacterEntered;
        }
    }

    public static void SetCandidateWindowPosition(Point2 position) => m_backend?.SetCandidateWindowPosition(position);

    public static void ShowSystemCandidateWindow(bool visible) => m_backend?.ShowSystemCandidateWindow(visible);

    static void OnCompositionChanged(string text, int caret) => CompositionChanged?.Invoke(text, caret);

    static void OnCharacterEntered(char character) => CharacterEntered?.Invoke(character);
}
