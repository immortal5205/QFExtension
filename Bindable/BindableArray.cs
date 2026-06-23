using System.Collections;
using System.Collections.Generic;
using QFramework;
using System;
using System.Linq;
namespace NuoYan.Extension
{
    public class EmptyUnRegister : IUnRegister
    {
        public void UnRegister() { }
    }
    public interface IReadonlyBindableArray<T>
    {
        int Length { get; } 
        T this[int index] { get; } 
        IReadOnlyList<T> List { get; } 
        IUnRegister RegisterArrayReplaced(Action<T[], T[]> onReplaced);
        IUnRegister RegisterElementAdded(Action<int, T> onAdded);
        IUnRegister RegisterElementRemoved(Action<int, T> onRemoved);
        IUnRegister RegisterElementChanged(Action<int, T, T> onChanged);
        IUnRegister RegisterWithInit(Action<int,T> onInit);
    }
    public interface IBindableArray<T> : IReadonlyBindableArray<T>
    {
        new T this[int index] { get; set; } 
        void SetValueWithoutEvent(T[] newItems);
        void Add(T item);
        void Insert(int index, T item);
        bool Remove(T item);
        void RemoveAt(int index);
        void ReplaceAt(int index, T newItem);
        void Clear();
        void SetItems(T[] newItems);
    }
    /// <summary>
    /// 内置事件的数组
    /// </summary>
    /// <typeparam name="T"></typeparam>
    [System.Serializable]
    public class BindableArray<T> : IBindableArray<T>,IEnumerable<T>
    {
        [UnityEngine.SerializeField]
        protected List<T> mItems = new List<T>();

        // 数组比较器（判断两个数组是否视为"相等"，默认比较长度和每个元素）
        public static Func<T[], T[], bool> ArrayComparer { get; set; } = DefaultArrayComparer;
        // 元素比较器（判断两个元素是否视为"相等"，默认用Equals）
        public static Func<T, T, bool> ElementComparer { get; set; } = DefaultElementComparer;


        // 默认比较逻辑
        private static bool DefaultArrayComparer(T[] a, T[] b)
        {
            if (a == b) return true; // 引用相同
            if (a == null || b == null) return false; // 一方为null
            if (a.Length != b.Length) return false; // 长度不同
            // 逐个元素比较
            for (int i = 0; i < a.Length; i++)
                if (!ElementComparer(a[i], b[i]))
                    return false;
            return true;
        }

        private static bool DefaultElementComparer(T a, T b)
        {
            if (a == null && b == null) return true; // 都为null
            if (a == null || b == null) return false; // 一方为null
            return a.Equals(b); // 调用元素自身的Equals
        }


        public BindableArray() { }
        public BindableArray(T[] defaultItems)
        {
            if (defaultItems != null)
                mItems.AddRange(defaultItems);
        }
        public BindableArray(IList<T> defaultItems)
        {
            if (defaultItems != null)
                mItems.AddRange(defaultItems);
        }


        // 自定义比较器（链式调用）
        public BindableArray<T> WithArrayComparer(Func<T[], T[], bool> comparer)
        {
            ArrayComparer = comparer;
            return this;
        }

        public BindableArray<T> WithElementComparer(Func<T, T, bool> comparer)
        {
            ElementComparer = comparer;
            return this;
        }


        // 接口实现：属性
        public int Length => mItems.Count;

        public T this[int index]
        {
            get => GetItem(index);
            set => ReplaceAt(index, value); // 索引器赋值时触发元素修改事件
        }

        // 显式实现只读索引器（避免接口冲突）
        T IReadonlyBindableArray<T>.this[int index] => GetItem(index);

        public IReadOnlyList<T> List => mItems.AsReadOnly(); // 暴露只读视图


        // 内部获取元素（校验索引）
        protected virtual T GetItem(int index)
        {
            if (index < 0 || index >= mItems.Count)
                throw new ArgumentOutOfRangeException(nameof(index), "索引超出数组范围");
            return mItems[index];
        }


        // 接口实现：修改方法
        public void SetValueWithoutEvent(T[] newItems)
        {
            mItems.Clear();
            if (newItems != null)
                mItems.AddRange(newItems);
        }

        public void Add(T item)
        {
            int index = mItems.Count;
            mItems.Add(item);
            mOnElementAdded.Trigger(index, item); // 触发添加事件
        }

        public void Insert(int index, T item)
        {
            if (index < 0 || index > mItems.Count)
                throw new ArgumentOutOfRangeException(nameof(index), "插入索引无效");
            mItems.Insert(index, item);
            mOnElementAdded.Trigger(index, item); // 触发添加事件
        }

        public bool Remove(T item)
        {
            int index = mItems.IndexOf(item);
            if (index == -1) return false;
            RemoveAt(index);
            return true;
        }

        public void RemoveAt(int index)
        {
            if (index < 0 || index >= mItems.Count)
                throw new ArgumentOutOfRangeException(nameof(index), "移除索引无效");
            T removedItem = mItems[index];
            mItems.RemoveAt(index);
            mOnElementRemoved.Trigger(index, removedItem); // 触发移除事件
        }

        public void ReplaceAt(int index, T newItem)
        {
            if (index < 0 || index >= mItems.Count)
                throw new ArgumentOutOfRangeException(nameof(index), "替换索引无效");
            
            T oldItem = mItems[index];
            if (ElementComparer(oldItem, newItem))
                return; // 元素未变化，不触发事件
            
            mItems[index] = newItem;
            mOnElementChanged.Trigger(index, oldItem, newItem); // 触发修改事件
        }

        public void Clear()
        {
            T[] oldItems = mItems.ToArray();
            mItems.Clear();
            mOnArrayReplaced.Trigger(oldItems, Array.Empty<T>()); // 触发替换事件（空数组）
        }

        public void SetItems(T[] newItems)
        {
            T[] oldItems = mItems.ToArray();
            newItems ??= Array.Empty<T>();

            if (ArrayComparer(oldItems, newItems))
                return; // 数组未变化，不触发事件
            
            SetValueWithoutEvent(newItems);
            mOnArrayReplaced.Trigger(oldItems, newItems); // 触发替换事件
        }

        private EasyEvent<T[], T[]> mOnArrayReplaced = new EasyEvent<T[], T[]>();
        private EasyEvent<int, T> mOnElementAdded = new EasyEvent<int, T>();
        private EasyEvent<int, T> mOnElementRemoved = new EasyEvent<int, T>();
        private EasyEvent<int, T, T> mOnElementChanged = new EasyEvent<int, T, T>();


        /// <summary>
        /// 注册数组整体替换事件（旧数组 -> 新数组）
        /// </summary>
        /// <param name="onReplaced"></param>
        /// <returns></returns>
        public IUnRegister RegisterArrayReplaced(Action<T[], T[]> onReplaced)
            => mOnArrayReplaced.Register(onReplaced);
        /// <summary>
        /// 注册元素添加事件（索引 -> 元素）
        /// </summary>
        /// <param name="onAdded"></param>
        /// <returns></returns>
        public IUnRegister RegisterElementAdded(Action<int, T> onAdded)
            => mOnElementAdded.Register(onAdded);

        /// <summary>
        /// 注册元素添加事件（索引 -> 元素），并立即触发一次
        /// </summary>
        /// <param name="onAdded">数据</param>
        /// <returns></returns>
        public IUnRegister RegisterElementAddedWithInit(Action<int, T> onAdded)
        {
            RegisterWithInit((i, v) => onAdded(i, v));
            return mOnElementAdded.Register(onAdded);
        }
        /// <summary>
        /// 注册元素移除事件（索引 -> 元素）
        /// </summary>
        /// <param name="onRemoved"></param>
        /// <returns></returns>
        public IUnRegister RegisterElementRemoved(Action<int, T> onRemoved)
            => mOnElementRemoved.Register(onRemoved);
        /// <summary>
        /// 注册元素修改事件（索引 -> 旧元素 -> 新元素）
        /// </summary>
        /// <param name="onChanged"></param>
        /// <returns></returns>
        public IUnRegister RegisterElementChanged(Action<int, T, T> onChanged)
            => mOnElementChanged.Register(onChanged);
        /// <summary>
        /// 注册时立即执行一次（用于初始化等场景）
        /// </summary>
        /// <param name="onInit"></param>
        /// <returns></returns>
        public IUnRegister RegisterWithInit(Action<int,T> onInit)
        {
            for (int i = 0; i < mItems.Count; i++)
            {
                onInit(i, mItems[i]);
            }
            return new EmptyUnRegister(); 
        }
        public IUnRegister RegisterElementRemovedWithInit(Action<int, T> onRemoved)
        {
            RegisterWithInit((i, v) => onRemoved(i, v));
            return mOnElementRemoved.Register(onRemoved);
        }
        public IUnRegister RegisterElementChangedWithInit(Action<int, T, T> onChanged)
        {
            RegisterWithInit((i, v) => onChanged(i, v, v));
            return mOnElementChanged.Register(onChanged);
        }


        


        public override string ToString()
            => $"[{string.Join(", ", mItems.Select(item => item?.ToString() ?? "null"))}]";

        public IEnumerator<T> GetEnumerator()
        {
            foreach (var item in mItems)
                yield return item;
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
    public interface IReadonlyBindableDictionary<T,V>
    {
        int Count { get; }
        bool ContainsKey(T key);
        V this[T key] { get; }
        IEnumerable<T> Keys { get; }
        IEnumerable<V> Values { get; }
        IEnumerator<KeyValuePair<T, V>> GetEnumerator();
        IUnRegister RegisterDictionaryReplaced(Action<Dictionary<T, V>, Dictionary<T, V>> onReplaced);
        IUnRegister RegisterElementAdded(Action<T, V> onAdded);
        IUnRegister RegisterElementRemoved(Action<T, V> onRemoved);
        IUnRegister RegisterElementChanged(Action<T, V, V> onChanged);
        IUnRegister RegisterWithInit(Action<T, V> onInit);
    }
    public interface IBindableDictionary<T,V> : IReadonlyBindableDictionary<T,V>
    {
        new V this[T key] { get; set; }
        void SetValueWithoutEvent(Dictionary<T, V> newDict);
        void Add(T key, V value);
        void Remove(T key);
        void Clear();
        void GetOrUpdate(T key, Func<V> updateFunc);
        void SetItems(Dictionary<T, V> newDict);
    }
    /// <summary>
    /// 内置事件的字典
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <typeparam name="V"></typeparam>
    [System.Serializable]
    public class BindableDictionary<T, V> : IBindableDictionary<T, V>,IEnumerable<KeyValuePair<T, V>>
    {
        [UnityEngine.SerializeField]
        protected Dictionary<T, V> mDict = new Dictionary<T, V>();
        public Dictionary<T, V> Dictionary => mDict;
        public static Func<Dictionary<T, V>, Dictionary<T, V>, bool> DictionaryComparer { get; set; } = DefaultDictionaryComparer;
        public static Func<V, V, bool> ValueComparer { get; set; } = DefaultValueComparer;
        private static bool DefaultDictionaryComparer(Dictionary<T, V> a, Dictionary<T, V> b)
        {
            if (a == b) return true; // 引用相同
            if (a == null || b == null) return false; // 一方为null
            if (a.Count != b.Count) return false; // 数量不同

            // 逐个键值对比较
            foreach (var pair in a)
            {
                if (!b.TryGetValue(pair.Key, out var bValue) || !ValueComparer(pair.Value, bValue))
                    return false;
            }
            return true;
        }

        private static bool DefaultValueComparer(V a, V b)
        {
            if (a == null && b == null) return true; // 都为null
            if (a == null || b == null) return false; // 一方为null
            return a.Equals(b); // 调用值自身的Equals
        }
        public BindableDictionary() { }

        public BindableDictionary(Dictionary<T, V> defaultDict)
        {
            if (defaultDict != null)
                foreach (var pair in defaultDict)
                    mDict[pair.Key] = pair.Value;
        }

        public BindableDictionary<T, V> WithDictionaryComparer(Func<Dictionary<T, V>, Dictionary<T, V>, bool> comparer)
        {
            DictionaryComparer = comparer;
            return this;
        }
        public BindableDictionary<T, V> WithValueComparer(Func<V, V, bool> comparer)
        {
            ValueComparer = comparer;
            return this;
        }
        public int Count => mDict.Count;

        public bool ContainsKey(T key) => mDict.ContainsKey(key);

        public V this[T key]
        {
            get => GetValue(key);
            set => SetValue(key, value);
        }

        V IReadonlyBindableDictionary<T, V>.this[T key] => GetValue(key);

        public IEnumerable<T> Keys => mDict.Keys;

        public IEnumerable<V> Values => mDict.Values;
        protected virtual V GetValue(T key)
        {
            if (!mDict.TryGetValue(key, out var value))
                throw new KeyNotFoundException($"字典中不存在键：{key}");
            return value;
        }

        protected virtual void SetValue(T key, V value)
        {
            if (mDict.TryGetValue(key, out var oldValue))
            {
                if (ValueComparer(oldValue, value))
                    return; // 值未变化，不触发事件

                // 更新值并触发修改事件
                mDict[key] = value;
                mOnElementChanged.Trigger(key, oldValue, value);
            }
            else
            {
                // 新增键值对并触发添加事件
                mDict[key] = value;
                mOnElementAdded.Trigger(key, value);
            }
        }
        public void SetValueWithoutEvent(Dictionary<T, V> newDict)
        {
            mDict.Clear();
            if (newDict != null)
                foreach (var pair in newDict)
                    mDict[pair.Key] = pair.Value;
        }

        public void Add(T key, V value)
        {
            if (mDict.ContainsKey(key))
                throw new InvalidOperationException($"键已存在：{key}");

            mDict[key] = value;
            mOnElementAdded.Trigger(key, value);
        }

        public void Remove(T key)
        {
            if (mDict.TryGetValue(key, out var value))
            {
                mDict.Remove(key);
                mOnElementRemoved.Trigger(key, value);
            }
        }

        public void Clear()
        {
            var oldDict = new Dictionary<T, V>(mDict); // 复制旧字典
            mDict.Clear();
            mOnDictionaryReplaced.Trigger(oldDict, new Dictionary<T, V>()); // 触发替换为空白字典事件
        }

        public void GetOrUpdate(T key, Func<V> updateFunc)
        {
            if (updateFunc == null)
                throw new ArgumentNullException(nameof(updateFunc));

            if (mDict.TryGetValue(key, out var oldValue))
            {
                var newValue = updateFunc();
                if (!ValueComparer(oldValue, newValue))
                {
                    mDict[key] = newValue;
                    mOnElementChanged.Trigger(key, oldValue, newValue);
                }
            }
            else
            {
                var newValue = updateFunc();
                mDict[key] = newValue;
                mOnElementAdded.Trigger(key, newValue);
            }
        }
        /// <summary>
        /// 更新指定键的值，如果值未变化则不触发事件
        /// </summary>
        /// <param name="key"></param>
        /// <param name="updateFunc"></param>
        /// <exception cref="ArgumentNullException"></exception>
        public void ReplaceAt(T key, Func<V, V> updateFunc)
        {
            if (updateFunc == null)
                throw new ArgumentNullException(nameof(updateFunc));

            if (mDict.TryGetValue(key, out var oldValue))
            {
                var newValue = updateFunc(oldValue);
                if (!ValueComparer(oldValue, newValue))
                {
                    mDict[key] = newValue;
                    mOnElementChanged.Trigger(key, oldValue, newValue);
                }
            }
        }
        public void ReplaceAt(T key, V newValue)
        {
            ReplaceAt(key, _ => newValue);
        }

        public void SetItems(Dictionary<T, V> newDict)
        {
            var oldDict = new Dictionary<T, V>(mDict); // 复制旧字典
            newDict ??= new Dictionary<T, V>();

            if (DictionaryComparer(oldDict, newDict))
                return; // 字典未变化，不触发事件

            SetValueWithoutEvent(newDict);
            mOnDictionaryReplaced.Trigger(oldDict, new Dictionary<T, V>(newDict)); // 触发整体替换事件
        }
        private EasyEvent<Dictionary<T, V>, Dictionary<T, V>> mOnDictionaryReplaced = new EasyEvent<Dictionary<T, V>, Dictionary<T, V>>();
        private EasyEvent<T, V> mOnElementAdded = new EasyEvent<T, V>();
        private EasyEvent<T, V> mOnElementRemoved = new EasyEvent<T, V>();
        private EasyEvent<T, V, V> mOnElementChanged = new EasyEvent<T, V, V>();
        public IUnRegister RegisterDictionaryReplaced(Action<Dictionary<T, V>, Dictionary<T, V>> onReplaced)
        => mOnDictionaryReplaced.Register(onReplaced);

        public IUnRegister RegisterElementAdded(Action<T, V> onAdded)
            => mOnElementAdded.Register(onAdded);
        
        public IUnRegister RegisterElementRemoved(Action<T, V> onRemoved)
            => mOnElementRemoved.Register(onRemoved);
        /// <summary>
        /// 元素修改事件（键 -> 旧值 -> 新值）
        /// </summary>
        /// <param name="onChanged"></param>
        /// <returns></returns>
        public IUnRegister RegisterElementChanged(Action<T, V, V> onChanged)
            => mOnElementChanged.Register(onChanged);

        public IUnRegister RegisterElementAddedWithInit(Action<T, V> onAdded)
        {
            RegisterWithInit((k, v) => onAdded(k, v));
            return mOnElementAdded.Register(onAdded);
        }
        public IUnRegister RegisterElementRemovedWithInit(Action<T, V> onRemoved)
        {
            RegisterWithInit((k, v) => onRemoved(k, v));
            return mOnElementRemoved.Register(onRemoved);
        }
        public IUnRegister RegisterElementChangedWithInit(Action<T, V, V> onChanged)
        {
            RegisterWithInit((k, v) => onChanged(k, v, v));
            return mOnElementChanged.Register(onChanged);
        }
        public IUnRegister RegisterWithInit(Action<T, V> onInit)
        {
            // 初始化时遍历所有键值对触发回调
            foreach (var pair in mDict)
                onInit(pair.Key, pair.Value);
            return new EmptyUnRegister();
        }
        public IEnumerator<KeyValuePair<T, V>> GetEnumerator() => mDict.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public override string ToString()
        {
            return $"{{ {string.Join(", ", mDict.Select(p => $"{p.Key}: {p.Value}"))} }}";
        }
    }
}

