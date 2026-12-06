using System.Globalization;

namespace Engine.Serialization {
    [HumanReadableConverter(typeof(DateTime))]
    public class DateTimeHumanReadableConverter : IHumanReadableConverter {
        public string ConvertToString(object value) => ((DateTime)value).ToString("O", CultureInfo.InvariantCulture);

        public object ConvertFromString(Type type, string data) =>
            DateTime.ParseExact(data, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    }
}
