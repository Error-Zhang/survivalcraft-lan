using System.Globalization;
using GameEntitySystem;

namespace Game;

public readonly struct EntityReference {
    public enum ReferenceType {
        Null,
        Local,
        ByEntityId,
        ByEntityName
    }

    readonly ReferenceType m_type;
    readonly string m_target;
    readonly string m_component;

    EntityReference(ReferenceType type, string target, string component) {
        m_type = type;
        m_target = target;
        m_component = component;
    }

    public string ReferenceString => m_type switch {
        ReferenceType.Null => "null:",
        ReferenceType.Local => $"local:{m_component}",
        ReferenceType.ByEntityId => $"id:{m_target}:{m_component}",
        ReferenceType.ByEntityName => $"name:{m_target}:{m_component}",
        _ => throw new InvalidOperationException("未知实体引用类型。")
    };

    public static EntityReference Null => default;

    public Entity GetEntity(Entity localEntity, IdToEntityMap idToEntityMap, bool throwIfNotFound) {
        Entity entity = m_type switch {
            ReferenceType.Null => null,
            ReferenceType.Local => localEntity,
            ReferenceType.ByEntityId => localEntity.Project.FindEntity(int.Parse(m_target, CultureInfo.InvariantCulture)),
            ReferenceType.ByEntityName => localEntity.Project.FindSubsystem<SubsystemNames>(true).FindEntityByName(m_target),
            _ => throw new InvalidOperationException("未知实体引用类型。")
        };
        return entity ?? (throwIfNotFound ? throw new InvalidOperationException($"找不到实体引用 {ReferenceString}。") : null);
    }

    public T GetComponent<T>(Entity localEntity, IdToEntityMap idToEntityMap, bool throwIfNotFound) where T : class =>
        GetEntity(localEntity, idToEntityMap, throwIfNotFound)?.FindComponent<T>(m_component, throwIfNotFound);

    public bool IsNullOrEmpty() => m_type switch {
        ReferenceType.Null => true,
        ReferenceType.Local => string.IsNullOrEmpty(m_component),
        ReferenceType.ByEntityId => m_target == "0",
        ReferenceType.ByEntityName => string.IsNullOrEmpty(m_target),
        _ => false
    };

    public static EntityReference Local(Component component) =>
        new(ReferenceType.Local, null, GetComponentName(component));

    public static EntityReference FromId(Component component) =>
        CreateIdReference(component?.Entity, GetComponentName(component));

    public static EntityReference FromId(Entity entity) => CreateIdReference(entity, null);

    public static EntityReference FromId(Entity entity, EntityToIdMap entityToIdMap) => FromId(entity);

    public static EntityReference FromId(Component component, EntityToIdMap entityToIdMap) => FromId(component);

    static EntityReference CreateIdReference(Entity entity, string component) => entity == null
        ? Null
        : new(ReferenceType.ByEntityId, entity.Id.ToString(CultureInfo.InvariantCulture), component);

    public static EntityReference FromName(Component component) =>
        CreateNameReference(component?.Entity, GetComponentName(component));

    public static EntityReference FromName(Entity entity) => CreateNameReference(entity, null);

    static EntityReference CreateNameReference(Entity entity, string component) => entity == null
        ? Null
        : new(ReferenceType.ByEntityName, entity.FindComponent<ComponentName>(throwOnError: true).Name, component);

    static string GetComponentName(Component component) => component?.ValuesDictionary?.DatabaseObject?.Name;

    public static EntityReference FromReferenceString(string referenceString) {
        if (string.IsNullOrEmpty(referenceString)) {
            return Null;
        }

        ReadOnlySpan<char> reference = referenceString.AsSpan();
        int firstSeparator = reference.IndexOf(':');
        if (firstSeparator < 0) {
            return new EntityReference(ReferenceType.Local, null, referenceString);
        }

        ReadOnlySpan<char> kind = reference[..firstSeparator];
        ReadOnlySpan<char> payload = reference[(firstSeparator + 1)..];
        int componentSeparator = payload.IndexOf(':');
        if (componentSeparator >= 0 && payload[(componentSeparator + 1)..].Contains(':')) {
            throw new FormatException($"实体引用 {referenceString} 包含多余字段。");
        }

        if (kind is "null" or "local") {
            if (componentSeparator >= 0) {
                throw new FormatException($"实体引用 {referenceString} 包含多余字段。");
            }
            return kind is "null" ? Null : new EntityReference(ReferenceType.Local, null, payload.ToString());
        }

        ReferenceType type = kind switch {
            "id" => ReferenceType.ByEntityId,
            "name" => ReferenceType.ByEntityName,
            _ => throw new FormatException($"未知实体引用类型 {kind}。")
        };
        ReadOnlySpan<char> target = componentSeparator < 0 ? payload : payload[..componentSeparator];
        string component = componentSeparator < 0 ? null : payload[(componentSeparator + 1)..].ToString();
        return new EntityReference(type, target.ToString(), component);
    }
}
