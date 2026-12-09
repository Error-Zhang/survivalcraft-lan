using System.Text.Json;

namespace Game {
    public abstract class RuntimeModSettingElement { }

    public class RuntimeModSettingPage : RuntimeModSettingElement {
        public string Id;
        public string Name;
        public string Title;
        public string Description;
        public List<RuntimeModSettingElement> Items = new();
    }

    public class RuntimeModSettingItem : RuntimeModSettingElement {
        public string Id;
        public string Name;
        public string Description;
        public Type Type;
        public object Default;
        /// <summary>
        /// 客户端编辑器能力名。配置层不保存 Widget CLR 类型。
        /// </summary>
        public string EditorName;
        public JsonElement? EditorProperties;
        public string CachedPath;
    }

    public class RuntimeModSettingSeparator : RuntimeModSettingElement { }

    public class RuntimeModSettingLabel : RuntimeModSettingElement {
        public string Id;
        public string Text;
    }
}
