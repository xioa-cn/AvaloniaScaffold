using System.Collections;
using System.Collections.Specialized;
using System.Collections.ObjectModel;

namespace Scaffold.Mvvm.Region.Services;

/// <summary>外部只读的视图集合，内部按引用标识视图并发布变更通知。</summary>
public sealed class ViewsCollection : IViewsCollection, IList {
    private readonly ObservableCollection<object> _items = new();
    public object this[int index] => _items[index];
    public int Count => _items.Count;
    bool IList.IsReadOnly => true;
    bool IList.IsFixedSize => true;
    bool ICollection.IsSynchronized => false;
    object ICollection.SyncRoot => ((ICollection)_items).SyncRoot;
    object? IList.this[int index] {
        get => _items[index];
        set => throw new NotSupportedException("请通过区域修改视图集合。");
    }

    /// <summary>提供 Avalonia ItemsSource 所需的非泛型只读列表查询。</summary>
    bool IList.Contains(object? value) => ((IList)this).IndexOf(value) >= 0;

    /// <summary>按引用查找视图在只读列表中的位置。</summary>
    int IList.IndexOf(object? value) {
        for (var index = 0; index < _items.Count; index++) {
            if (ReferenceEquals(_items[index], value)) { return index; }
        }
        return -1;
    }

    /// <summary>复制视图引用到目标数组。</summary>
    void ICollection.CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);

    /// <summary>禁止绕过区域添加视图。</summary>
    int IList.Add(object? value) => throw new NotSupportedException("请通过区域添加视图。");

    /// <summary>禁止绕过区域清空视图。</summary>
    void IList.Clear() => throw new NotSupportedException("请通过区域移除视图。");

    /// <summary>禁止绕过区域插入视图。</summary>
    void IList.Insert(int index, object? value) => throw new NotSupportedException("请通过区域添加视图。");

    /// <summary>禁止绕过区域移除视图。</summary>
    void IList.Remove(object? value) => throw new NotSupportedException("请通过区域移除视图。");

    /// <summary>禁止绕过区域按索引移除视图。</summary>
    void IList.RemoveAt(int index) => throw new NotSupportedException("请通过区域移除视图。");
    public event NotifyCollectionChangedEventHandler? CollectionChanged {
        add => _items.CollectionChanged += value;
        remove => _items.CollectionChanged -= value;
    }

    /// <summary>按引用检查视图，避免视图的 Equals 重写影响成员身份。</summary>
    internal bool Contains(object view) => _items.Any(item => ReferenceEquals(item, view));

    /// <summary>添加尚未存在的视图。</summary>
    internal void Add(object view) {
        if (!Contains(view)) { _items.Add(view); }
    }

    /// <summary>按引用移除视图。</summary>
    internal void Remove(object view) {
        for (var index = 0; index < _items.Count; index++) {
            if (ReferenceEquals(_items[index], view)) {
                _items.RemoveAt(index);
                return;
            }
        }
    }

    /// <summary>枚举当前视图。</summary>
    public IEnumerator<object> GetEnumerator() => _items.GetEnumerator();

    /// <summary>提供非泛型枚举。</summary>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
