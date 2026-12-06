using System.Globalization;

namespace Engine.Serialization;

[HumanReadableConverter(typeof(sbyte))]
public sealed class SByteHumanReadableConverter : IHumanReadableConverter {
    public string ConvertToString(object value) => ((sbyte)value).ToString(CultureInfo.InvariantCulture);

    public object ConvertFromString(Type type, string data) => sbyte.Parse(data, CultureInfo.InvariantCulture);
}
