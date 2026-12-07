using Engine.Graphics;
using SharpAstro.Fonts;

namespace Engine.Media;

public sealed class SystemFontFace {
    public string FilePath { get; init; }
    public string Family { get; init; }
    public VectorFontStyle Style { get; init; }
    public int FaceIndex { get; init; }
    public bool IsMono { get; init; }

    // 浏览器可以直接提供内存中的字体数据。原生平台读取 FilePath。
    public byte[] Data { get; init; }
}

public interface ISystemFontProvider {
    bool IsSupported => true;

    bool ScanAttempted => true;

    bool ScanSucceeded => false;

    Task ScanAsync() => Task.CompletedTask;

    List<SystemFontFace> Discover(string languageName);
}

public static class FontLocator {
    static volatile ISystemFontProvider s_provider;

    public static void SetProvider(ISystemFontProvider provider) {
        ArgumentNullException.ThrowIfNull(provider);
        s_provider = provider;
    }

    public static bool IsSupported => s_provider?.IsSupported == true;

    public static bool SystemFontsScanAttempted => s_provider?.ScanAttempted == true;

    public static bool SystemFontsScanSucceeded => s_provider?.ScanSucceeded == true;

    public static Task ScanLocalFontsAsync() => s_provider?.ScanAsync() ?? Task.CompletedTask;

    public static List<SystemFontFace> Discover(string languageName) => s_provider?.Discover(languageName) ?? [];

    // OS/2 表的 fsSelection 位 5 表示粗体，位 0 表示斜体。
    public static VectorFontStyle MapFaceStyle(OpenTypeFont face) {
        const int BoldFlag = 1 << 5;
        const int ItalicFlag = 1;
        int flags = face.Os2?.FsSelection ?? 0;
        return (flags & (BoldFlag | ItalicFlag)) switch {
            BoldFlag => VectorFontStyle.Bold,
            ItalicFlag => VectorFontStyle.Italic,
            BoldFlag | ItalicFlag => VectorFontStyle.BoldItalic,
            _ => VectorFontStyle.Regular
        };
    }

    public static bool HasRenderableOutlines(OpenTypeFont font) => font.Glyf != null || font.HasCffOutlines;

    // 共享字体集合的字节，避免同一次枚举为各字重重复读盘。
    public static bool ProbeFaceOutlines(string path, int faceIndex, Dictionary<string, byte[]> cache = null) {
        try {
            if (cache == null || !cache.TryGetValue(path, out byte[] data)) {
                data = File.ReadAllBytes(path);
                cache?.Add(path, data);
            }
            if (HasRenderableOutlines(OpenTypeFont.Load(data, faceIndex))) {
                return true;
            }
            Log.Warning($"[FontLocator] No renderable outlines in {path}, face {faceIndex}.");
        }
        catch (Exception error) {
            Log.Warning($"[FontLocator] Failed to read {path}, face {faceIndex}: {error.Message}");
        }
        return false;
    }

    public static SystemFontFace ProbeFontFile(string path, string family, VectorFontStyle style, bool isMono) {
        try {
            OpenTypeFont[] faces = OpenTypeFont.LoadAll(File.ReadAllBytes(path));
            for (int index = 0; index < faces.Length; index++) {
                OpenTypeFont face = faces[index];
                if (MapFaceStyle(face) != style) {
                    continue;
                }
                if (!HasRenderableOutlines(face)) {
                    Log.Warning($"[FontLocator] No renderable outlines in {path}, face {index}.");
                    continue;
                }
                return new SystemFontFace {
                    FilePath = path,
                    Family = family,
                    Style = style,
                    FaceIndex = index,
                    IsMono = isMono
                };
            }
        }
        catch (Exception error) {
            Log.Warning($"[FontLocator] Failed to read {path}: {error.Message}");
        }
        return null;
    }
}
