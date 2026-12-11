using System.Text.Json;

namespace Game;

/// <summary>
/// 客户端消费的模组设置描述符。
/// 描述符是解析后的只读快照，控件层只能读取配置，不能在运行时修改模组定义。
/// </summary>
public abstract class RuntimeModSettingElement;

public sealed class RuntimeModSettingPage : RuntimeModSettingElement
{
    IReadOnlyList<RuntimeModSettingElement> m_items = [];

    public required string Id { get; init; }

    public string Name { get; init; }

    public string Title { get; init; }

    public string Description { get; init; }

    /// <summary>
    /// 页面子项的冻结快照，避免配置解析器或模组代码在注册后修改运行时目录。
    /// </summary>
    public IReadOnlyList<RuntimeModSettingElement> Items {
        get => m_items;
        init => m_items = Array.AsReadOnly((value ?? []).ToArray());
    }
}

public sealed class RuntimeModSettingItem : RuntimeModSettingElement
{
    public required string Id { get; init; }

    public string Name { get; init; }

    public string Description { get; init; }

    public required Type Type { get; init; }

    public object Default { get; init; }

    /// <summary>
    /// 客户端编辑器能力名。配置层不保存 Widget CLR 类型。
    /// </summary>
    public string EditorName { get; init; }

    public JsonElement? EditorProperties { get; init; }

    /// <summary>
    /// 运行时索引路径，仅由设置运行时状态在注册阶段写入。
    /// </summary>
    public string CachedPath { get; internal set; }
}

public sealed class RuntimeModSettingSeparator : RuntimeModSettingElement;

public sealed class RuntimeModSettingLabel : RuntimeModSettingElement
{
    public string Id { get; init; }

    public string Text { get; init; }
}
