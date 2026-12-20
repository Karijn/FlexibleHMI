using CommunicationManager.Interfaces;
using CommunicationManagerRuntime = global::CommunicationManager.CommunicationManager;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager.Interfaces;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

namespace CommunicationManager.UI;

/// <summary>Coordinates serial connection channels and the communication log shown in the add-in view.</summary>
public partial class CommunicationManagerViewModel : TreeItemNode, ITreeItemDocumentData, IDocumentDataChangeNotifier, IDocumentItemDetached, IVariabeleUsageProvider
{
    private readonly Func<CommunicationManagerRuntime> _communicationManagerFactory;
    private readonly IVariableHandler _variableHandler;
    private readonly DirectMessageHistoryStore _historyStore;
    private readonly IStructTypeRegistry? _structTypeRegistry;
    private bool _isDetached = true;

    /// <summary>Creates the manager view model with factories and services shared by its channels.</summary>
    /// <param name="communicationManagerFactory">Creates an independent runtime manager for each channel.</param>
    /// <param name="variableHandler">Provides the document properties available for mapping.</param>
    /// <param name="historyStore">Loads and saves each channel's direct-message history.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public CommunicationManagerViewModel(
        Func<CommunicationManagerRuntime> communicationManagerFactory,
        IVariableHandler variableHandler,
        DirectMessageHistoryStore historyStore,
        IStructTypeRegistry? structTypeRegistry = null)
    {
        _communicationManagerFactory = communicationManagerFactory ?? throw new ArgumentNullException(nameof(communicationManagerFactory));
        _variableHandler = variableHandler ?? throw new ArgumentNullException(nameof(variableHandler));
        _historyStore = historyStore ?? throw new ArgumentNullException(nameof(historyStore));
        _structTypeRegistry = structTypeRegistry;
        FilteredMessages = CollectionViewSource.GetDefaultView(Messages);
        FilteredMessages.Filter = item => item is CommunicationLogEntry entry && Log.IsVisible(entry);
        Log.FilterChanged += (_, _) => FilteredMessages.Refresh();
        Log.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Log.SelectedMessages)) OnPropertyChanged(nameof(SelectedMessages));
            else if (e.PropertyName == nameof(Log.SelectedMessageTypeFilter)) OnPropertyChanged(nameof(SelectedMessageTypeFilter));
        };
        Name = "Communication Manager";
        Description = "Communicate with external devices over serial ports and MQTT.";
        Image = CommunicationManagerCreator.GetIcon();
        Channels.Add(CreateChannel());
    }

    /// <summary>Gets the independently configurable serial channels displayed by the view.</summary>
    public ObservableCollection<CommunicationChannelViewModel> Channels { get; } = [];

    /// <summary>Gets the independently configured MQTT connections.</summary>
    public ObservableCollection<MqttConnectionViewModel> MqttConnections { get; } = [];

    /// <inheritdoc/>
    public event EventHandler? DocumentDataChanged;

    /// <inheritdoc/>
    public IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        Channels.SelectMany((channel, index) =>
            VariabeleReference.From((channel.ConnectionControlPropertyName, $"Connection {index + 1} ({channel.PortName}), connection control"))
                .Concat(channel.Mappings.SelectMany(mapping =>
                    VariabeleReference.From((mapping.PropertyName, $"Connection {index + 1} ({channel.PortName}), mapping {mapping.ExternalName}")))))
            .Concat(MqttConnections.SelectMany((connection, index) =>
                VariabeleReference.From((connection.ConnectionControlPropertyName, $"MQTT connection {index + 1} ({connection.Name}), connection control"))
                    .Concat(connection.Mappings.SelectMany(mapping =>
                        VariabeleReference.From((mapping.PropertyName, $"MQTT connection {index + 1} ({connection.Name}), topic {mapping.Topic}")))))),
        name => VariabeleBinding.GetRootName(_variableHandler, name));

    /// <summary>Gets the UI-independent communication log state.</summary>
    public CommunicationLogViewModel Log { get; } = new();

    /// <summary>Gets the incoming and outgoing lines displayed in the communication log.</summary>
    public ObservableCollection<CommunicationLogEntry> Messages => Log.Messages;

    /// <summary>Gets the available message-type filters.</summary>
    public ObservableCollection<string> MessageTypeFilters => Log.MessageTypeFilters;

    /// <summary>Gets the WPF view of filtered messages.</summary>
    public ICollectionView FilteredMessages { get; }

    /// <summary>Gets or sets the selected message-type filter.</summary>
    public string SelectedMessageTypeFilter
    {
        get => Log.SelectedMessageTypeFilter;
        set => Log.SelectedMessageTypeFilter = value;
    }

    /// <summary>Gets the message-name filters discovered from log entries.</summary>
    public ObservableCollection<CommunicationMessageFilter> MessageNameFilters => Log.MessageNameFilters;

    /// <summary>Gets the current manager status or the most recent shutdown error.</summary>
    [ObservableProperty]
    private string _status = string.Empty;

    /// <summary>Gets or sets whether the manager section is expanded in the view.</summary>
    [ObservableProperty]
    private bool _isManagerExpanded = true;

    /// <summary>Gets or sets whether the communication log section is expanded in the view.</summary>
    [ObservableProperty]
    private bool _isLogExpanded = true;

    /// <summary>Adds a newly configured serial channel.</summary>
    [RelayCommand]
    private void AddChannel()
    {
        var channel = CreateChannel();
        Channels.Add(channel);
        DocumentDataChanged?.Invoke(this, EventArgs.Empty);
        if (!_isDetached) channel.ActivateConnectionControl();
    }

    /// <inheritdoc/>
    public void OnDocumentItemReattached()
    {
        if (!_isDetached) return;
        _isDetached = false;
        foreach (var channel in Channels) channel.ActivateConnectionControl();
        foreach (var connection in MqttConnections) connection.ActivateConnectionControl();
    }

    /// <inheritdoc/>
    public void OnDocumentItemDetached()
    {
        if (_isDetached) return;
        StopRuntimeActivity();
    }

    /// <summary>Stops, disposes, and removes the specified channel.</summary>
    /// <param name="channel">The channel to remove; null or an unowned channel is ignored.</param>
    [RelayCommand]
    private void RemoveChannel(CommunicationChannelViewModel? channel)
    {
        if (channel is null || !Channels.Contains(channel))
        {
            return;
        }

        try
        {
            channel.StopRuntimeActivity();
            channel.Dispose();
            channel.PropertyChanged -= OnChannelPropertyChanged;
            channel.MappingsChanged -= OnChannelMappingsChanged;
            Channels.Remove(channel);
            DocumentDataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception) when (
            exception is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            Status = $"Unable to disconnect {channel.PortName}: {exception.Message}";
        }
    }

    [RelayCommand]
    private void AddMqttConnection()
    {
        if (_structTypeRegistry is null)
        {
            Status = "MQTT requires a struct type registry.";
            return;
        }
        var connection = CreateMqttConnection();
        MqttConnections.Add(connection);
        DocumentDataChanged?.Invoke(this, EventArgs.Empty);
        if (!_isDetached) connection.ActivateConnectionControl();
    }

    [RelayCommand]
    private void RemoveMqttConnection(MqttConnectionViewModel? connection)
    {
        if (connection is null || !MqttConnections.Remove(connection)) return;
        connection.SettingsChanged -= OnMqttSettingsChanged;
        connection.Dispose();
        DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }

    private MqttConnectionViewModel CreateMqttConnection()
    {
        var connection = new MqttConnectionViewModel(_variableHandler,
            _structTypeRegistry ?? throw new InvalidDataException("MQTT requires a struct type registry."), AddMessage);
        connection.SettingsChanged += OnMqttSettingsChanged;
        return connection;
    }

    private void OnMqttSettingsChanged(object? sender, EventArgs eventArgs)
    {
        if (sender is MqttConnectionViewModel connection && MqttConnections.Contains(connection))
            DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }

    private CommunicationChannelViewModel CreateChannel()
    {
        var channel = new CommunicationChannelViewModel(_communicationManagerFactory(), _variableHandler, _historyStore, AddMessage);
        channel.PropertyChanged += OnChannelPropertyChanged;
        channel.MappingsChanged += OnChannelMappingsChanged;
        return channel;
    }

    private void OnChannelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName is nameof(CommunicationChannelViewModel.ConnectionName) or nameof(CommunicationChannelViewModel.ConnectionControlPropertyName)
            or nameof(CommunicationChannelViewModel.PortName) or nameof(CommunicationChannelViewModel.BaudRate) &&
            sender is CommunicationChannelViewModel channel && Channels.Contains(channel))
            DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnChannelMappingsChanged(object? sender, EventArgs eventArgs)
    {
        if (sender is CommunicationChannelViewModel channel && Channels.Contains(channel))
            DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }

    private void AddMessage(CommunicationLogEntry entry)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            Messages.Add(entry);
            return;
        }

        dispatcher.BeginInvoke(new Action(() => Messages.Add(entry)), DispatcherPriority.DataBind);
    }

    [RelayCommand]
    private void SelectAllMessageNames() => Log.SelectAllMessageNamesCommand.Execute(null);

    [RelayCommand]
    private void DeselectAllMessageNames() => Log.DeselectAllMessageNamesCommand.Execute(null);

    /// <summary>Gets a summary of the checked direction/name combinations.</summary>
    public string SelectedMessages => Log.SelectedMessages;

    /// <summary>Gets the document-tree kind identifier for this item.</summary>
    public override string Kind => CommunicationManagerCreator.DefaultKind;

    /// <summary>Gets zero because a Communication Manager item cannot contain child items.</summary>
    public override int MaxChildren => 0;

    /// <summary>Gets the description shown for this leaf item's child rule.</summary>
    public override string ChildRule => "No Children here";

    /// <summary>Gets whether this item can accept child items; always false.</summary>
    public override bool CanAcceptChildren => false;

    /// <summary>Stops every channel and suspends property control.</summary>
    /// <exception cref="IOException">One or more channels could not be stopped.</exception>
    public override void StopRuntimeActivity()
    {
        _isDetached = true;
        var errors = new List<Exception>();
        foreach (var channel in Channels)
        {
            try
            {
                channel.StopRuntimeActivity();
            }
            catch (Exception exception) when (
                exception is IOException or InvalidOperationException or UnauthorizedAccessException)
            {
                errors.Add(exception);
            }
        }

        foreach (var connection in MqttConnections) connection.StopRuntimeActivity();

        if (errors.Count > 0)
        {
            Status = $"Unable to stop all serial connections: {string.Join("; ", errors.Select(error => error.Message))}";
            throw new IOException(Status, new AggregateException(errors));
        }

        Status = "Disconnected";
    }

    /// <summary>Creates a copy of this item with its document settings and channel configuration.</summary>
    /// <returns>A new manager view model with copied tree-item metadata and saved settings.</returns>
    public override TreeItemNode Copy()
    {
        var copy = new CommunicationManagerViewModel(_communicationManagerFactory, _variableHandler, _historyStore, _structTypeRegistry);
        Copy(copy);
        copy.LoadDocumentData(SaveDocumentData());
        return copy;
    }

    /// <summary>Serializes channel settings and the manager and log expansion states.</summary>
    /// <returns>A JSON value suitable for storing with the document item.</returns>
    public JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(
        new CommunicationDocumentSettings(
            Channels.Select(channel => new CommunicationChannelSettings(
                channel.PortName,
                channel.BaudRate,
                channel.Mappings.Select(mapping => new MappingSettings(
                    mapping.PropertyName,
                    mapping.ExternalName,
                    mapping.SendUpdates,
                    mapping.ArrayMapping?.ToMapping(),
                    mapping.IsNotMapped)).ToList(),
                channel.HistoryId,
                channel.ConnectionName,
                channel.ConnectionControlPropertyName)).ToList(),
            IsManagerExpanded,
            IsLogExpanded,
            MqttConnections.Select(connection => new MqttConnectionSettings(
                connection.Name, connection.Host, connection.Port,
                connection.Mappings.Select(mapping => new MqttMappingSettings(mapping.PropertyName, mapping.Topic, mapping.Receive, mapping.Send, mapping.Format, mapping.Selector)).ToList(),
                connection.Username, connection.ConnectionControlPropertyName)).ToList()));

    /// <summary>Validates and restores channel settings, including legacy single-channel settings.</summary>
    /// <param name="data">The JSON value previously saved for this document item.</param>
    /// <exception cref="InvalidDataException">The supplied settings or channel configuration is invalid.</exception>
    /// <exception cref="JsonException">The JSON value cannot be deserialized as valid settings.</exception>
    /// <exception cref="InvalidOperationException">The JSON value has an unsupported structure.</exception>
    public void LoadDocumentData(JsonElement data)
    {
        List<CommunicationChannelSettings> channels;
        List<MqttConnectionSettings> mqttConnections = [];
        if (data.TryGetProperty("Channels", out _))
        {
            var settings = data.Deserialize<CommunicationDocumentSettings>();
            if (settings?.Channels is null || settings.Channels.Any(channel => channel is null))
            {
                throw new InvalidDataException("The document contains invalid communication manager settings.");
            }

            channels = settings.Channels;
            mqttConnections = settings.MqttConnections ?? [];
            if (mqttConnections.Any(connection => connection is null ||
                connection.Mappings is null || connection.Mappings.Any(mapping => mapping is null)))
                throw new InvalidDataException("The document contains invalid MQTT connection settings.");
            if (mqttConnections.Count > 0 && _structTypeRegistry is null)
                throw new InvalidDataException("MQTT requires a struct type registry.");
            IsManagerExpanded = settings.IsManagerExpanded;
            IsLogExpanded = settings.IsLogExpanded;
        }
        else
        {
            var legacySettings = data.Deserialize<LegacyCommunicationSettings>();
            if (legacySettings is null || legacySettings.BaudRate <= 0 || legacySettings.Mappings is null ||
                legacySettings.Mappings.Any(mapping => mapping is null))
            {
                throw new InvalidDataException("The document contains invalid communication manager settings.");
            }

            channels =
            [
                new CommunicationChannelSettings(
                    legacySettings.PortName,
                    legacySettings.BaudRate,
                    legacySettings.Mappings,
                    null)
            ];
        }

        foreach (var channel in channels)
        {
            if (channel.BaudRate <= 0 || channel.Mappings is null || channel.Mappings.Any(mapping => mapping is null ||
                (mapping.ArrayMapping is not null && (mapping.ArrayMapping.Fields is null || mapping.ArrayMapping.Fields.Any(field => field is null || string.IsNullOrWhiteSpace(field.FieldName) || field.Index is < 0 or > 4095)))))
            {
                throw new InvalidDataException("The document contains invalid serial connection settings.");
            }
        }

        foreach (var connection in MqttConnections)
        {
            connection.SettingsChanged -= OnMqttSettingsChanged;
            connection.Dispose();
        }
        MqttConnections.Clear();

        foreach (var existingChannel in Channels)
        {
            existingChannel.Dispose();
            existingChannel.PropertyChanged -= OnChannelPropertyChanged;
            existingChannel.MappingsChanged -= OnChannelMappingsChanged;
        }

        Channels.Clear();
        foreach (var channel in channels)
        {
            var viewModel = CreateChannel();
            viewModel.PortName = channel.PortName ?? string.Empty;
            viewModel.BaudRate = channel.BaudRate;
            viewModel.ConnectionName = channel.ConnectionName ?? string.Empty;
            viewModel.ConnectionControlPropertyName = channel.ConnectionControlPropertyName ?? string.Empty;
            foreach (var mapping in channel.Mappings!)
            {
                viewModel.Mappings.Add(new CommunicationMappingViewModel(
                    mapping.PropertyName ?? string.Empty,
                    mapping.ExternalName ?? string.Empty)
                {
                    SendUpdates = mapping.SendUpdates,
                    ArrayMapping = mapping.ArrayMapping is null ? null : new ArrayStructMappingViewModel(mapping.ArrayMapping.Fields, mapping.ArrayMapping.SendAsArray),
                    IsNotMapped = mapping.IsNotMapped
                });
            }

            viewModel.LoadDirectMessageHistory(channel.HistoryId);
            viewModel.RefreshPortsCommand.Execute(null);
            viewModel.RefreshPropertiesCommand.Execute(null);
            Channels.Add(viewModel);
            if (!_isDetached) viewModel.ActivateConnectionControl();
        }

        foreach (var settings in mqttConnections)
        {
            var connection = CreateMqttConnection();
            connection.Name = settings.Name ?? string.Empty;
            connection.Host = settings.Host ?? string.Empty;
            connection.Port = settings.Port;
            connection.Username = settings.Username ?? string.Empty;
            connection.ConnectionControlPropertyName = settings.ConnectionControlPropertyName ?? string.Empty;
            foreach (var mapping in settings.Mappings!)
                connection.Mappings.Add(new MqttMappingViewModel { PropertyName = mapping.PropertyName ?? string.Empty, Topic = mapping.Topic ?? string.Empty, Receive = mapping.Receive, Send = mapping.Send, Format = mapping.Format ?? "Text", Selector = mapping.Selector ?? string.Empty });
            connection.RefreshPropertiesCommand.Execute(null);
            MqttConnections.Add(connection);
            if (!_isDetached) connection.ActivateConnectionControl();
        }
    }

    private sealed record CommunicationDocumentSettings(
        List<CommunicationChannelSettings>? Channels,
        bool IsManagerExpanded = true,
        bool IsLogExpanded = true,
        List<MqttConnectionSettings>? MqttConnections = null);

    private sealed record MqttConnectionSettings(string? Name, string? Host, int Port, List<MqttMappingSettings>? Mappings, string? Username = null, string? ConnectionControlPropertyName = null);
    private sealed record MqttMappingSettings(string? PropertyName, string? Topic, bool Receive, bool Send, string? Format = null, string? Selector = null);

    private sealed record CommunicationChannelSettings(
        string? PortName,
        int BaudRate,
        List<MappingSettings>? Mappings,
        Guid? HistoryId = null,
        string? ConnectionName = null,
        string? ConnectionControlPropertyName = null);

    private sealed record LegacyCommunicationSettings(
        string? PortName,
        int BaudRate,
        List<MappingSettings>? Mappings);

    private sealed record MappingSettings(string? PropertyName, string? ExternalName, bool SendUpdates, CommunicationArrayStructMapping? ArrayMapping = null, bool IsNotMapped = false);
}
