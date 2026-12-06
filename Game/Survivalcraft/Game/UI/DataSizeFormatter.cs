using System.Globalization;

namespace Game;

public static class DataSizeFormatter {
    static readonly string[] s_units = ["KB", "MB", "GB", "TB", "PB", "EB"];

    public static string Format(long bytes, int significantDigits = 3) {
        if (bytes < 1024) {
            return "1KB";
        }

        double size = bytes / 1024d;
        int unit = 0;
        while (size >= 1024 && unit < s_units.Length - 1) {
            size /= 1024;
            unit++;
        }

        int decimals = 0;
        if (unit > 0) {
            int integerDigits = (int)Math.Log10(size) + 1;
            decimals = Math.Max(Math.Clamp(significantDigits, 0, 15) - integerDigits, 0);
        }
        ReadOnlySpan<char> format = decimals == 0 ? "0" : "0.##############"[..(decimals + 2)];
        Span<char> buffer = stackalloc char[64];
        if (size.TryFormat(buffer, out int written, format, CultureInfo.CurrentCulture)) {
            return string.Concat(buffer[..written], s_units[unit]);
        }
        return string.Concat(size.ToString(format.ToString(), CultureInfo.CurrentCulture), s_units[unit]);
    }
}
