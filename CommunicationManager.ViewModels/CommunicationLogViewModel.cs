using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommunicationManager.ViewModels;

/// <summary>One timestamped serial or MQTT log message.</summary>
public sealed record CommunicationLogEntry(DateTime Timestamp, string PortName, string Direction, string Message)
{
    /// <summary>Gets the MQTT topic when present.</summary>
    public string? Topic { get; init; }
    /// <summary>Gets the MQTT topic or serial protocol name, if any.</summary>
    public string? ExternalName
    {
        get
        {
            if (Topic is not null) return Topic;
            var separator = Message.IndexOf(':');
            if (!Message.StartsWith('!') || separator < 2) return null;
            var name = Message[1..separator].Trim();
            return name.Length == 0 ? null : name;
        }
    }
}

/// <summary>A selectable direction and protocol-name pair.</summary>
public sealed partial class CommunicationMessageFilter : ObservableObject
{
    public CommunicationMessageFilter(string direction, string? externalName)
    {
        Direction = direction;
        ExternalName = externalName;
        Label = $"{direction}: {(externalName is null ? "(No external name)" : $"!{externalName}")}";
    }
    public string Label { get; }
    public string Direction { get; }
    public string? ExternalName { get; }
    [ObservableProperty] private bool _isChecked = true;
}

/// <summary>UI-independent log data and filter state. Mutate on the owning UI thread.</summary>
public sealed partial class CommunicationLogViewModel : ObservableObject
{
    public const string AllMessageTypes = "All message types";
    private bool _updatingFilters;

    public CommunicationLogViewModel() => Messages.CollectionChanged += OnMessagesChanged;

    public ObservableCollection<CommunicationLogEntry> Messages { get; } = [];
    public ObservableCollection<string> MessageTypeFilters { get; } = [AllMessageTypes];
    public ObservableCollection<CommunicationMessageFilter> MessageNameFilters { get; } = [];
    public event EventHandler? FilterChanged;

    [ObservableProperty] private string _selectedMessageTypeFilter = AllMessageTypes;
    partial void OnSelectedMessageTypeFilterChanged(string value) => FilterChanged?.Invoke(this, EventArgs.Empty);

    public bool IsVisible(CommunicationLogEntry entry) =>
        (SelectedMessageTypeFilter == AllMessageTypes || string.Equals(entry.Direction, SelectedMessageTypeFilter, StringComparison.Ordinal)) &&
        (MessageNameFilters.FirstOrDefault(filter => string.Equals(entry.Direction, filter.Direction, StringComparison.Ordinal) &&
            string.Equals(entry.ExternalName, filter.ExternalName, StringComparison.Ordinal))?.IsChecked ?? true);

    public string SelectedMessages
    {
        get
        {
            var selected = MessageNameFilters.Where(filter => filter.IsChecked).ToArray();
            if (selected.Length == 0) return "No items";
            if (selected.Length == MessageNameFilters.Count) return "All items";
            return selected.Length == 1 ? selected[0].Label : "Multiple items";
        }
    }

    private void OnMessagesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (args.NewItems is null) return;
        foreach (CommunicationLogEntry entry in args.NewItems)
        {
            if (!MessageTypeFilters.Contains(entry.Direction, StringComparer.Ordinal)) MessageTypeFilters.Add(entry.Direction);
            if (MessageNameFilters.Any(filter => string.Equals(filter.Direction, entry.Direction, StringComparison.Ordinal) &&
                string.Equals(filter.ExternalName, entry.ExternalName, StringComparison.Ordinal))) continue;
            var filter = new CommunicationMessageFilter(entry.Direction, entry.ExternalName);
            filter.PropertyChanged += OnFilterChanged;
            MessageNameFilters.Add(filter);
            OnPropertyChanged(nameof(SelectedMessages));
        }
    }

    private void OnFilterChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(CommunicationMessageFilter.IsChecked) || _updatingFilters) return;
        FilterChanged?.Invoke(this, EventArgs.Empty);
        OnPropertyChanged(nameof(SelectedMessages));
    }

    [RelayCommand] private void SelectAllMessageNames() => SetChecked(true);
    [RelayCommand] private void DeselectAllMessageNames() => SetChecked(false);
    private void SetChecked(bool value)
    {
        _updatingFilters = true;
        try { foreach (var filter in MessageNameFilters) filter.IsChecked = value; }
        finally { _updatingFilters = false; }
        FilterChanged?.Invoke(this, EventArgs.Empty);
        OnPropertyChanged(nameof(SelectedMessages));
    }
}
