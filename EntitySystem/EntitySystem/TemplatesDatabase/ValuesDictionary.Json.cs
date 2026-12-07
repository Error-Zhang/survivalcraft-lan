using System;
using System.Text;
using MessagePack;

namespace TemplatesDatabase {
    public partial class ValuesDictionary {
        public string ToJsonText() => QuoteNonFiniteJsonValues(MessagePackSerializer.ConvertToJson(ToMessagePack()));

        public void ApplyOverridesUseJson(string jsonText, out byte[] data) {
            data = MessagePackSerializer.ConvertFromJson(QuoteNonFiniteJsonValues(jsonText), s_messagePackOptions);
            ApplyOverridesUseMessagePack(data);
        }

        static string QuoteNonFiniteJsonValues(string json) {
            ArgumentNullException.ThrowIfNull(json);
            StringBuilder quoted = null;
            int unquotedStart = 0;
            for (int i = 0; i < json.Length; i++) {
                if (json[i] == '"') {
                    // 跳过字符串及其中的转义字符，避免修改名称和字符串值。
                    for (++i; i < json.Length; i++) {
                        if (json[i] == '\\') {
                            i++;
                        }
                        else if (json[i] == '"') {
                            break;
                        }
                    }
                    continue;
                }

                ReadOnlySpan<char> remaining = json.AsSpan(i);
                int length = json[i] switch {
                    'I' when remaining.StartsWith("Infinity", StringComparison.Ordinal) => 8,
                    '-' when remaining.StartsWith("-Infinity", StringComparison.Ordinal) => 9,
                    'N' when remaining.StartsWith("NaN", StringComparison.Ordinal) => 3,
                    _ => 0
                };
                if (length == 0
                    || (i > 0 && json[i - 1] is not (':' or '[' or ',' or ' ' or '\t' or '\r' or '\n'))
                    || (i + length < json.Length && json[i + length] is not (']' or '}' or ',' or ' ' or '\t' or '\r' or '\n'))) {
                    continue;
                }

                // JSON 的数值语法不包含无穷和 NaN，类型标签仍用于还原浮点值。
                quoted ??= new StringBuilder(json.Length);
                quoted.Append(json.AsSpan(unquotedStart, i - unquotedStart));
                quoted.Append('"').Append(remaining[..length]).Append('"');
                unquotedStart = i + length;
                i = unquotedStart - 1;
            }
            return quoted == null ? json : quoted.Append(json.AsSpan(unquotedStart)).ToString();
        }
    }
}
