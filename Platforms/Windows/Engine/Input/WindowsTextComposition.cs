using System.Buffers;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Engine.Input;

sealed class WindowsTextComposition : ITextCompositionBackend, IDisposable {
    const uint WmKillFocus = 0x0008;
    const uint WmChar = 0x0102;
    const uint WmImeStartComposition = 0x010d;
    const uint WmImeEndComposition = 0x010e;
    const uint WmImeComposition = 0x010f;
    const uint WmImeSetContext = 0x0281;
    const uint WmImeNotify = 0x0282;
    const uint WmImeChar = 0x0286;
    const uint ImnChangeCandidate = 0x0003;
    const uint ImnCloseCandidate = 0x0004;
    const uint ImnOpenCandidate = 0x0005;
    const uint GcsCompStr = 0x0008;
    const uint GcsCursorPos = 0x0080;
    const uint IscShowUiCandidateWindow = 0x0000000f;
    const uint IscShowUiCompositionWindow = 0x80000000;
    const uint CfsPoint = 0x02;
    const uint CfsCandidatePos = 0x40;
    const int CandidateHeaderSize = 24;

    readonly nint m_window;
    readonly nint m_previousContext;
    readonly SubclassCallback m_callback;
    nint m_context;
    bool m_enabled;
    bool m_composing;
    bool m_showSystemCandidates = true;
    bool m_wasImeOpen;

    public WindowsTextComposition(nint window) {
        m_window = window;
        m_callback = HandleMessage;
        m_context = ImmCreateContext();
        if (m_context == 0) {
            throw new InvalidOperationException("无法创建窗口输入法上下文。");
        }
        if (!SetWindowSubclass(window, m_callback, 0, 0)) {
            int error = Marshal.GetLastPInvokeError();
            ImmDestroyContext(m_context);
            throw new Win32Exception(error, "无法注册窗口输入法。");
        }
        m_previousContext = ImmAssociateContext(window, 0);
    }

    public bool Enabled {
        get => m_enabled;
        set {
            if (m_enabled == value || m_context == 0) {
                return;
            }
            m_enabled = value;
            if (value) {
                CreateCaret(m_window, 0, 2, 10);
                ImmAssociateContext(m_window, m_context);
            }
            else {
                ImmAssociateContext(m_window, 0);
                DestroyCaret();
                EndComposition();
            }
        }
    }

    public TextCandidates Candidates { get; private set; } = TextCandidates.Empty;

    public event Action<string, int> CompositionChanged;
    public event Action<char> CharacterEntered;

    public void ShowSystemCandidateWindow(bool visible) => m_showSystemCandidates = visible;

    public void SetCandidateWindowPosition(Point2 position) {
        if (!m_enabled || !m_showSystemCandidates) {
            return;
        }
        // 兼容读取系统光标位置的输入法，以及读取 IMM 窗口位置的输入法。
        SetCaretPos(position.X, position.Y);
        CandidateForm candidate = new() { Style = CfsCandidatePos, Position = position };
        ImmSetCandidateWindow(m_context, in candidate);
        CompositionForm composition = new() { Style = CfsPoint, Position = position };
        ImmSetCompositionWindow(m_context, in composition);
    }

    public void Dispose() {
        if (m_context == 0) {
            return;
        }
        RemoveWindowSubclass(m_window, m_callback, 0);
        if (m_enabled) {
            DestroyCaret();
        }
        m_enabled = false;
        Candidates = TextCandidates.Empty;
        ImmAssociateContext(m_window, m_previousContext);
        ImmDestroyContext(m_context);
        m_context = 0;
    }

    nint HandleMessage(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data) {
        if (m_enabled) {
            try {
                switch (message) {
                    case WmChar:
                        CharacterEntered?.Invoke((char)wParam);
                        break;
                    case WmImeChar:
                        CharacterEntered?.Invoke((char)wParam);
                        return 0;
                    case WmKillFocus:
                        m_wasImeOpen = ImmGetOpenStatus(m_context);
                        break;
                    case WmImeSetContext when wParam != 0:
                        ImmAssociateContext(window, m_context);
                        if (m_wasImeOpen) {
                            ImmSetOpenStatus(m_context, true);
                        }
                        uint hidden = IscShowUiCompositionWindow;
                        if (!m_showSystemCandidates) {
                            hidden |= IscShowUiCandidateWindow;
                        }
                        lParam = (nint)((nuint)lParam & ~(nuint)hidden);
                        break;
                    case WmImeStartComposition:
                        m_composing = true;
                        Candidates = TextCandidates.Empty;
                        CompositionChanged?.Invoke(string.Empty, 0);
                        return 0;
                    case WmImeComposition when ((uint)lParam & (GcsCompStr | GcsCursorPos)) != 0:
                        ReadComposition();
                        break;
                    case WmImeComposition when lParam == 0:
                    case WmImeEndComposition:
                        EndComposition();
                        break;
                    case WmImeNotify:
                        switch ((uint)wParam) {
                            case ImnOpenCandidate:
                            case ImnChangeCandidate:
                                ReadCandidates();
                                ReadComposition();
                                break;
                            case ImnCloseCandidate:
                                Candidates = TextCandidates.Empty;
                                break;
                        }
                        if (!m_showSystemCandidates) {
                            return 0;
                        }
                        break;
                }
            }
            catch (Exception exception) {
                Log.Error($"处理窗口输入法消息失败。{exception}");
            }
        }
        return DefSubclassProc(window, message, wParam, lParam);
    }

    void EndComposition() {
        Candidates = TextCandidates.Empty;
        if (!m_composing) {
            return;
        }
        m_composing = false;
        CompositionChanged?.Invoke(string.Empty, 0);
    }

    unsafe void ReadComposition() {
        m_composing = true;
        int byteCount = ImmGetCompositionString(m_context, GcsCompStr, null, 0);
        if (byteCount <= 0) {
            CompositionChanged?.Invoke(string.Empty, 0);
            return;
        }
        byte[] buffer = ArrayPool<byte>.Shared.Rent(byteCount);
        try {
            fixed (byte* pointer = buffer) {
                int received = ImmGetCompositionString(m_context, GcsCompStr, pointer, (uint)byteCount);
                if (received <= 0 || received > byteCount) {
                    return;
                }
                string text = new((char*)pointer, 0, received / sizeof(char));
                int caret = Math.Clamp(ImmGetCompositionString(m_context, GcsCursorPos, null, 0), 0, text.Length);
                CompositionChanged?.Invoke(text, caret);
            }
        }
        finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    unsafe void ReadCandidates() {
        uint byteCount = ImmGetCandidateList(m_context, 0, null, 0);
        if (byteCount < CandidateHeaderSize || byteCount > int.MaxValue) {
            Candidates = TextCandidates.Empty;
            return;
        }
        byte[] buffer = ArrayPool<byte>.Shared.Rent((int)byteCount);
        try {
            fixed (byte* pointer = buffer) {
                uint received = ImmGetCandidateList(m_context, 0, pointer, byteCount);
                Candidates = received >= CandidateHeaderSize && received <= byteCount
                    ? ParseCandidates(buffer.AsSpan(0, (int)received))
                    : TextCandidates.Empty;
            }
        }
        finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    static TextCandidates ParseCandidates(ReadOnlySpan<byte> data) {
        ReadOnlySpan<uint> header = MemoryMarshal.Cast<byte, uint>(data);
        uint count = header[2];
        uint selection = header[3];
        uint pageStart = header[4];
        uint pageSize = header[5];
        if (count > header.Length - 6 || pageStart >= count || pageSize == 0) {
            return TextCandidates.Empty;
        }

        int firstStringOffset = CandidateHeaderSize + (int)count * sizeof(uint);
        string[] items = new string[Math.Min(pageSize, count - pageStart)];
        for (int i = 0; i < items.Length; i++) {
            uint offset = header[6 + (int)pageStart + i];
            if (offset < firstStringOffset || offset >= data.Length || (offset & 1) != 0) {
                return TextCandidates.Empty;
            }
            ReadOnlySpan<char> text = MemoryMarshal.Cast<byte, char>(data[(int)offset..]);
            int terminator = text.IndexOf('\0');
            if (terminator < 0) {
                return TextCandidates.Empty;
            }
            items[i] = new string(text[..terminator]);
        }
        int selectedIndex = selection >= pageStart && selection - pageStart < items.Length
            ? (int)(selection - pageStart)
            : -1;
        return new TextCandidates(items, selectedIndex, items.Length);
    }

    delegate nint SubclassCallback(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data);

    [StructLayout(LayoutKind.Sequential)]
    struct CandidateForm {
        public uint Index;
        public uint Style;
        public Point2 Position;
        public Rectangle Area;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct CompositionForm {
        public uint Style;
        public Point2 Position;
        public Rectangle Area;
    }

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetWindowSubclass(nint window, SubclassCallback callback, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool RemoveWindowSubclass(nint window, SubclassCallback callback, nuint id);

    [DllImport("comctl32.dll")]
    static extern nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);

    [DllImport("imm32.dll")]
    static extern nint ImmCreateContext();

    [DllImport("imm32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool ImmDestroyContext(nint context);

    [DllImport("imm32.dll")]
    static extern nint ImmAssociateContext(nint window, nint context);

    [DllImport("imm32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool ImmGetOpenStatus(nint context);

    [DllImport("imm32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool ImmSetOpenStatus(nint context, [MarshalAs(UnmanagedType.Bool)] bool open);

    [DllImport("imm32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool ImmSetCandidateWindow(nint context, in CandidateForm form);

    [DllImport("imm32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool ImmSetCompositionWindow(nint context, in CompositionForm form);

    [DllImport("imm32.dll", EntryPoint = "ImmGetCompositionStringW")]
    static extern unsafe int ImmGetCompositionString(nint context, uint index, byte* buffer, uint bufferLength);

    [DllImport("imm32.dll", EntryPoint = "ImmGetCandidateListW")]
    static extern unsafe uint ImmGetCandidateList(nint context, uint index, byte* buffer, uint bufferLength);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool CreateCaret(nint window, nint bitmap, int width, int height);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetCaretPos(int x, int y);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DestroyCaret();
}
