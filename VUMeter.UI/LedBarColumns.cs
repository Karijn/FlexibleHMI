using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;

namespace VUMeter.UI;

internal sealed class LedBarColumn : ObservableObject
{
    private readonly LedBarViewModel _owner;
    public LedBarColumn(LedBarViewModel owner, int number) { _owner = owner; Number = number; }
    public int Number { get; }
    public string PropertyName { get => _owner.GetColumnProperty(Number); set => _owner.SetColumnProperty(Number, value); }
    public string Status => _owner.GetColumnStatus(Number);
    public LedBarColumnExtras Extras => _owner.GetColumnExtras(Number);
    internal void Refresh() { OnPropertyChanged(nameof(PropertyName)); RefreshStatus(); }
    internal void RefreshStatus() { OnPropertyChanged(nameof(Status)); _owner.PeekColumnExtras(Number)?.NotifyResolved(); }
    internal bool BelongsTo(LedBarViewModel owner) => ReferenceEquals(_owner, owner);
}

internal sealed class LedBarColumns : IList, INotifyCollectionChanged, INotifyPropertyChanged
{
    private readonly LedBarViewModel _owner;
    private readonly Dictionary<int, WeakReference<LedBarColumn>> _items = new();
    private int _created;
    public LedBarColumns(LedBarViewModel owner) => _owner = owner;
    public int Count => _owner.ColumnCount;
    public object? this[int index]
    {
        get
        {
            if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (_items.TryGetValue(index, out var reference) && reference.TryGetTarget(out var existing)) return existing;
            if (++_created % 256 == 0) Prune();
            var item = new LedBarColumn(_owner, index + 1);
            _items[index] = new WeakReference<LedBarColumn>(item);
            return item;
        }
        set => throw new NotSupportedException();
    }
    public event NotifyCollectionChangedEventHandler? CollectionChanged;
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Reset()
    {
        _items.Clear();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
    public void Refresh(int number)
    {
        if (_items.TryGetValue(number - 1, out var reference) && reference.TryGetTarget(out var item)) item.Refresh();
    }
    public void RefreshStatuses(bool refreshProperties = false)
    {
        foreach (var reference in _items.Values.ToArray())
            if (reference.TryGetTarget(out var item))
            {
                if (refreshProperties) item.Refresh();
                else item.RefreshStatus();
            }
        Prune();
    }
    private void Prune()
    {
        foreach (var index in _items.Where(pair => !pair.Value.TryGetTarget(out _)).Select(pair => pair.Key).ToArray()) _items.Remove(index);
    }
    public int IndexOf(object? value) => value is LedBarColumn item && item.BelongsTo(_owner) && item.Number <= Count ? item.Number - 1 : -1;
    public bool Contains(object? value) => IndexOf(value) >= 0;
    public bool IsReadOnly => true;
    public bool IsFixedSize => true;
    public bool IsSynchronized => false;
    public object SyncRoot => this;
    public int Add(object? value) => throw new NotSupportedException();
    public void Clear() => throw new NotSupportedException();
    public void Insert(int index, object? value) => throw new NotSupportedException();
    public void Remove(object? value) => throw new NotSupportedException();
    public void RemoveAt(int index) => throw new NotSupportedException();
    public void CopyTo(Array array, int index) { foreach (var item in this) array.SetValue(item, index++); }
    public IEnumerator GetEnumerator() { for (var index = 0; index < Count; index++) yield return this[index]; }
}
