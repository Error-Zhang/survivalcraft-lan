namespace Engine.Serialization {
    public abstract class InputArchive : Archive {
        Dictionary<int, object> m_objectById = [];

        DynamicArray<object> m_stack = new();

        public ReadOnlyList<object> Stack => new(m_stack);

        protected InputArchive(int version, object context) : base(version, context) { }

        protected new void Reset(int version, object context) {
            base.Reset(version, context);
            m_objectById.Clear();
            m_stack.Clear();
        }

        public abstract void Serialize(string name, ref sbyte value);

        public abstract void Serialize(string name, ref byte value);

        public abstract void Serialize(string name, ref short value);

        public abstract void Serialize(string name, ref ushort value);

        public abstract void Serialize(string name, ref int value);

        public abstract void Serialize(string name, ref uint value);

        public abstract void Serialize(string name, ref long value);

        public abstract void Serialize(string name, ref ulong value);

        public abstract void Serialize(string name, ref float value);

        public abstract void Serialize(string name, ref double value);

        public abstract void Serialize(string name, ref bool value);

        public abstract void Serialize(string name, ref char value);

        public abstract void Serialize(string name, ref string value);

        public abstract void Serialize(string name, ref byte[] value);

        public abstract void Serialize(string name, int length, ref byte[] value);

        public abstract void SerializeCollection<T>(string name, ICollection<T> collection);

        public abstract void SerializeDictionary<K, V>(string name, IDictionary<K, V> dictionary);

        public void Serialize(string name, Type type, ref object value) {
            ReadObject(name, GetSerializeData(type, true), ref value, true);
        }

        public void Serialize(string name, Type type, object value) {
            if (value == null) {
                throw new InvalidOperationException("Value cannot be null");
            }
            ReadObject(name, GetSerializeData(type, true), ref value, false);
        }

        public void Serialize<T>(string name, T value) where T : class {
            ReadObject(name, GetSerializeData(typeof(T), true), ref value, false);
        }

        public void Serialize<T>(string name, ref T value) {
            ReadObject(name, GetSerializeData(typeof(T), true), ref value, true);
        }

        public void Serialize<T>(string name, Action<T> setter) {
            T value = default;
            ReadObject(name, GetSerializeData(typeof(T), true), ref value, true);
            setter(value);
        }

        public T Serialize<T>(string name) {
            T value = default;
            ReadObject(name, GetSerializeData(typeof(T), true), ref value, true);
            return value;
        }

        public object Serialize(string name, Type type) {
            object value = null;
            Serialize(name, type, ref value);
            return value;
        }

        public List<T> SerializeCollection<T>(string name) {
            List<T> list = new();
            SerializeCollection(name, list);
            return list;
        }

        public void SerializeCollection<T>(string name, Action<T> adder) {
            List<T> list = new();
            SerializeCollection(name, list);
            foreach (T item in list) {
                adder(item);
            }
        }

        public Dictionary<K, V> SerializeDictionary<K, V>(string name) {
            Dictionary<K, V> dictionary = new();
            SerializeDictionary(name, dictionary);
            return dictionary;
        }

        public T FindParentObject<T>(bool throwIfNotFound = true) where T : class {
            for (int num = m_stack.Count - 1; num >= 0; num--) {
                if (m_stack[num] is T result) {
                    return result;
                }
            }
            if (throwIfNotFound) {
                throw new InvalidOperationException($"Required parent object of type {typeof(T).FullName} not found on serialization stack.");
            }
            return null;
        }

        public abstract void ReadObjectInfo(out int? objectId, out bool isReference, out Type runtimeType);

        protected void ReadDictionaryValue<K, V>(string name, SerializeData serializeData, IDictionary<K, V> dictionary, K key) {
            bool exists = dictionary.TryGetValue(key, out V existing);
            V value = existing;
            ReadObject(name, serializeData, ref value, !exists);
            if (!exists) {
                dictionary.Add(key, value);
            }
            else if (typeof(V).IsValueType || !ReferenceEquals(existing, value)) {
                dictionary[key] = value;
            }
        }

        protected virtual void ReadObject(string name, SerializeData staticSerializeData, ref object value, bool allowOverwriteOfExistingObject) {
            if (!staticSerializeData.UseObjectInfo
                || !UseObjectInfos) {
                ReadObjectWithoutObjectInfo(staticSerializeData, ref value);
            }
            else {
                ReadObjectWithObjectInfo(staticSerializeData, ref value, allowOverwriteOfExistingObject);
            }
        }

        protected virtual void ReadObject<T>(string name, SerializeData staticSerializeData, ref T value, bool allowOverwriteOfExistingObject) {
            if (staticSerializeData.IsValueType) {
                staticSerializeData.VerifySerializable();
                ((SerializeData<T>)staticSerializeData).ReadGeneric(this, ref value);
            }
            else {
                object value2 = value;
                ReadObject(name, staticSerializeData, ref value2, allowOverwriteOfExistingObject);
                value = (T)value2;
            }
        }

        void ReadObjectWithoutObjectInfo(SerializeData staticSerializeData, ref object value) {
            Type type = value?.GetType();
            SerializeData serializeData = !(type == null) && !(staticSerializeData.Type == type)
                ? GetSerializeData(type, false)
                : staticSerializeData;
            if (serializeData.AutoConstruct == AutoConstructMode.Yes
                && value == null) {
                value = Activator.CreateInstance(serializeData.Type, true);
            }
            serializeData.VerifySerializable();
            serializeData.Read(this, ref value);
        }

        void ReadObjectWithObjectInfo(SerializeData staticSerializeData, ref object value, bool allowOverwriteOfExistingObject) {
            ReadObjectInfo(out int? objectId, out bool isReference, out Type runtimeType);
            if (isReference && objectId == 0) {
                if (!allowOverwriteOfExistingObject
                    && value != null) {
                    throw new InvalidOperationException("Serializing null reference into an existing object.");
                }
                value = null;
                return;
            }
            if (isReference) {
                if (!allowOverwriteOfExistingObject
                    && value != null) {
                    throw new InvalidOperationException("Serializing a reference into an existing object.");
                }
                if (!objectId.HasValue || !m_objectById.TryGetValue(objectId.Value, out object reference)
                    || !staticSerializeData.Type.IsInstanceOfType(reference)) {
                    throw new InvalidDataException($"归档中没有适用于 {staticSerializeData.Type.FullName} 的对象引用 {objectId}。");
                }
                value = reference;
                return;
            }
            if (objectId is <= 0 || (objectId.HasValue && m_objectById.ContainsKey(objectId.Value))) {
                throw new InvalidDataException($"归档中的对象定义编号无效或重复：{objectId}。");
            }
            if (runtimeType != null && !staticSerializeData.Type.IsAssignableFrom(runtimeType)) {
                throw new InvalidDataException($"归档中的类型 {runtimeType.FullName} 与 {staticSerializeData.Type.FullName} 不兼容。");
            }
            Type existingType = value?.GetType();
            if (existingType != null && runtimeType != null && runtimeType != existingType) {
                throw new InvalidOperationException("Serialized object has different type than existing object.");
            }
            Type type = existingType ?? runtimeType;
            SerializeData serializeData = type == null ? staticSerializeData : GetSerializeData(type, false);
            serializeData.VerifySerializable();
            if (serializeData.AutoConstruct == AutoConstructMode.Yes
                && value == null) {
                value = serializeData.CreateInstance();
            }
            // 先登记已经构造的实例，允许读取其内部指向自身的引用。
            if (objectId.HasValue && value != null) {
                m_objectById.Add(objectId.Value, value);
            }
            m_stack.Add(value);
            try {
                serializeData.Read(this, ref value);
                if (objectId.HasValue) {
                    m_objectById[objectId.Value] = value;
                }
            }
            catch {
                if (objectId.HasValue) {
                    m_objectById.Remove(objectId.Value);
                }
                throw;
            }
            finally {
                m_stack.RemoveAtEnd();
            }
        }
    }
}
