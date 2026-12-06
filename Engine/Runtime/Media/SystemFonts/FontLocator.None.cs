#if !(WINDOWS || ANDROID || LINUX || BROWSER)
namespace Engine.Media {
    public static partial class FontLocator {
        public static bool IsSupported => false;

        public static List<SystemFontFace> Discover(string languageName) => [];

        public static bool SystemFontsScanAttempted => false;
    }
}
#endif
