using System.Xml.Linq;
using Engine.Serialization;
using XmlUtilities;

namespace Game;

/// <summary>
/// 处理数据驱动模组设置的 XML 节点和字符串值转换。
/// </summary>
internal static class ModSettingsPersistence
{
    public static Dictionary<string, string> ReadValues(XElement modElement)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        XElement dataDrivenSettings = modElement?.Element("DataDrivenSettings");
        if (dataDrivenSettings == null)
        {
            return values;
        }

        foreach (XElement itemElement in dataDrivenSettings.Elements("Item"))
        {
            string path = XmlUtils.GetAttributeValue<string>(itemElement, "Path", null);
            if (path != null)
            {
                values[path] = XmlUtils.GetAttributeValue<string>(itemElement, "Value", null);
            }
        }

        return values;
    }

    public static bool TryConvert(string value, Type type, out object result, out Exception error)
    {
        try
        {
            result = HumanReadableConverter.ConvertFromString(type, value);
            error = null;
            return true;
        }
        catch (Exception exception)
        {
            result = null;
            error = exception;
            return false;
        }
    }

    public static void WriteValues(
        string packageName,
        IReadOnlyDictionary<string, RuntimeModSettingItem> items,
        Func<string, object> getValue,
        XElement modElement)
    {
        string prefix = packageName + "/";
        XElement dataDrivenSettings = new("DataDrivenSettings");
        foreach (KeyValuePair<string, RuntimeModSettingItem> entry in items)
        {
            if (!entry.Key.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            RuntimeModSettingItem item = entry.Value;
            XElement itemElement = new("Item");
            XmlUtils.SetAttributeValue(itemElement, "Path", entry.Key[prefix.Length..]);
            XmlUtils.SetAttributeValue(itemElement, "Type", item.Type.FullName);
            XmlUtils.SetAttributeValue(itemElement, "Value", HumanReadableConverter.ConvertToString(getValue(entry.Key) ?? item.Default));
            dataDrivenSettings.Add(itemElement);
        }

        if (dataDrivenSettings.HasElements)
        {
            modElement.Add(dataDrivenSettings);
        }
    }
}
