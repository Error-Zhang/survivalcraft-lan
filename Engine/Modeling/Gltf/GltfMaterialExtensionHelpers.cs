using System.Reflection;
using System.Text.Json.Nodes;

namespace Engine.Media;

/// <summary>
/// GLTF 材质扩展转换辅助方法。
/// </summary>
static class GltfMaterialExtensionHelpers {
    static readonly Dictionary<Type, PropertyInfo> s_namePropertyCache = new();
    static readonly Dictionary<Type, PropertyInfo> s_propertiesPropertyCache = new();

    public static float GetChannelFactor(dynamic channel, string factorName, float defaultValue) {
        if (channel == null) {
            return defaultValue;
        }
        try {
            return channel.GetFactor(factorName);
        }
        catch {
            return defaultValue;
        }
    }

    public static ModelMaterialTexture LoadTextureFromChannel(ModelData modelData, dynamic channel) {
        if (channel == null || channel.Texture == null) {
            return null;
        }
        int textureIndex = modelData.GetTextureIndex(channel.Texture.LogicalIndex);
        if (textureIndex < 0) {
            return null;
        }
        ModelMaterialTexture texture = new(textureIndex, channel.TextureCoordinate);
        dynamic transform = channel.TextureTransform;
        if (transform != null) {
            texture.SetTransform(transform.Offset, transform.Scale, transform.Rotation);
        }
        return texture;
    }

    public static object GetUnknownExtension(object target, string extensionName) {
        if (target == null) {
            return null;
        }
        PropertyInfo extensionsProperty = target.GetType().GetProperty("Extensions", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (extensionsProperty?.GetValue(target) is not System.Collections.IEnumerable extensions) {
            return null;
        }
        foreach (object extension in extensions) {
            Type extensionType = extension.GetType();
            if (!s_namePropertyCache.TryGetValue(extensionType, out PropertyInfo nameProperty)) {
                nameProperty = extensionType.GetProperty("Name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                s_namePropertyCache[extensionType] = nameProperty;
            }
            if (nameProperty?.GetValue(extension)?.ToString() == extensionName) {
                return extension;
            }
        }
        return null;
    }

    public static object GetExtensionProperty(object unknownExtension, string propertyName) {
        if (unknownExtension == null) {
            return null;
        }
        Type extensionType = unknownExtension.GetType();
        if (!s_propertiesPropertyCache.TryGetValue(extensionType, out PropertyInfo propertiesProperty)) {
            propertiesProperty = extensionType.GetProperty("Properties", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            s_propertiesPropertyCache[extensionType] = propertiesProperty;
        }
        IReadOnlyDictionary<string, JsonNode> properties = propertiesProperty?.GetValue(unknownExtension) as IReadOnlyDictionary<string, JsonNode>;
        return properties != null && properties.TryGetValue(propertyName, out JsonNode value) ? value : null;
    }

    public static float GetExtensionFloat(object extension, string propertyName, float defaultValue = 0f) {
        object value = GetExtensionProperty(extension, propertyName);
        if (value is JsonValue jsonValue && jsonValue.TryGetValue(out float result)) {
            return result;
        }
        if (value != null) {
            try {
                return Convert.ToSingle(value);
            }
            catch {
            }
        }
        return defaultValue;
    }

    public static Vector3 GetExtensionColor(object extension, string propertyName, Vector3? defaultValue = null) {
        object value = GetExtensionProperty(extension, propertyName);
        if (value is JsonArray array && array.Count >= 3) {
            return new Vector3(
                array[0]?.GetValue<float>() ?? 0f,
                array[1]?.GetValue<float>() ?? 0f,
                array[2]?.GetValue<float>() ?? 0f);
        }
        return defaultValue ?? Vector3.One;
    }

    public static (int? textureIndex, int? texCoord) GetExtensionTextureInfo(object extension, string propertyName) {
        object value = GetExtensionProperty(extension, propertyName);
        if (value is JsonObject obj) {
            return (obj["index"]?.GetValue<int>(), obj["texCoord"]?.GetValue<int>());
        }
        return (null, null);
    }
}
