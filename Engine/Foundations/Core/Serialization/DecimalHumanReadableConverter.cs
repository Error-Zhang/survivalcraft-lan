using System.Globalization;

namespace Engine.Serialization {
    [HumanReadableConverter(typeof(decimal))]
    public class DecimalHumanReadableConverter : IHumanReadableConverter {
        public string ConvertToString(object value) => ((decimal)value).ToString(CultureInfo.InvariantCulture);

        public object ConvertFromString(Type type, string data) =>
            decimal.Parse(data, NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture);
    }
}
