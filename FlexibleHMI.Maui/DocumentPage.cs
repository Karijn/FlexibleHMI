using System.Text.Json;
using FlexibleHMI.DocumentModel;
using VariabeleManager;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.Maui;

/// <summary>Read-only inspection of existing HMI document trees.</summary>
public sealed class DocumentPage : ContentPage
{
    private readonly Label _status = new() { Text = "Open an HMI document to inspect its items." };
    private readonly CollectionView _items = new() { SelectionMode = SelectionMode.Single };
    private readonly Button _open = new() { Text = "Open HMI document" };
    private readonly IVariableHandler _variables;
    private readonly IStructTypeRegistry _registry;
    private readonly CommunicationPage _communication;
    private bool _hasDocument;

    public DocumentPage(IVariableHandler variables, IStructTypeRegistry registry, CommunicationPage communication)
    {
        _variables = variables;
        _registry = registry;
        _communication = communication;
        Title = "Document";
        _items.ItemTemplate = new DataTemplate(() =>
        {
            var label = new Label { LineBreakMode = LineBreakMode.TailTruncation };
            label.SetBinding(Label.TextProperty, nameof(DocumentItemRow.Text));
            return label;
        });
        _items.SelectionChanged += ItemSelected;
        _open.Clicked += OpenClicked;
        Content = new Grid
        {
            Padding = 16,
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) },
            Children = { _open, _status, _items }
        };
        Grid.SetRow(_status, 1);
        Grid.SetRow(_items, 2);
    }

    private async void OpenClicked(object? sender, EventArgs e)
    {
        _open.IsEnabled = false;
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Open HMI document" });
            if (file is null) return;
            await using var stream = await file.OpenReadAsync();
            var document = await HmiDocument.LoadAsync(stream);
            var lines = new List<DocumentItemRow>();
            void AddItems(IReadOnlyList<HmiItem> items, int depth)
            {
                foreach (var item in items)
                {
                    string support = item.Kind is "buttons-control" or "grid-control" or "vu-meter-control" || FlightInstrumentModel.Supports(item.Kind) || PointViewerModel.Supports(item.Kind) ? "select for preview" : "not rendered";
                    lines.Add(new DocumentItemRow($"{new string(' ', depth * 2)}{item.Name} [{item.Kind}] - {support}", item));
                    AddItems(item.Children, depth + 1);
                }
            }
            AddItems(document.Items, 0);
            if (_communication.HasActiveConnections) { _status.Text = "Disconnect communication sessions before opening another document."; return; }
            if ((_hasDocument || _variables.GetVariableNames().Any() || _registry.GetDefinitions().Any(definition => !StructTypeRegistry.IsBuiltIn(definition.Name))) && !await DisplayAlertAsync("Replace variables?", "Opening this document replaces the current variables and struct definitions. Unsaved changes will be lost.", "Open", "Cancel")) return;
            if (_communication.HasActiveConnections) { _status.Text = "Disconnect communication sessions before opening another document."; return; }
            DocumentVariables.Load(document.Properties, _variables, _registry);
            _items.ItemsSource = lines;
            _hasDocument = true;
            _status.Text = $"{file.FileName}: {lines.Count} items; document variables loaded. Select a supported item for a preview. Variable changes are not saved to the file.";
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            _status.Text = $"Could not open document: {exception.Message}. The previous document, if any, remains displayed.";
        }
        finally
        {
            _open.IsEnabled = true;
        }
    }

    private async void ItemSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not DocumentItemRow row) return;
        _items.SelectedItem = null;
        if (row.Item.Kind is not ("buttons-control" or "grid-control" or "vu-meter-control") && !FlightInstrumentModel.Supports(row.Item.Kind) && !PointViewerModel.Supports(row.Item.Kind)) return;
        try
        {
            if (row.Item.Kind == "grid-control")
            {
                await Navigation.PushModalAsync(new CellGridPreviewPage(row.Item, _variables));
                return;
            }
            if (!row.Item.Raw.TryGetProperty("Data", out var data)) throw new InvalidDataException("Item has no settings.");
            if (row.Item.Kind == "buttons-control")
                await Navigation.PushModalAsync(new ButtonsPreviewPage(row.Item.Name, ButtonsControlModel.Load(data, _variables), _variables));
            else if (row.Item.Kind == "vu-meter-control")
                await Navigation.PushModalAsync(new VuMeterPreviewPage(row.Item.Name, VuMeterModel.Load(data, _variables), _variables));
            else if (PointViewerModel.Supports(row.Item.Kind))
                await Navigation.PushModalAsync(new PointViewerPreviewPage(row.Item.Name, PointViewerModel.Load(row.Item.Kind, data, _variables), _variables));
            else
                await Navigation.PushModalAsync(new FlightInstrumentPreviewPage(row.Item.Name, FlightInstrumentModel.Load(row.Item.Kind, data, _variables), _variables));
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException)
        {
            _status.Text = $"Could not preview '{row.Item.Name}': {exception.Message}";
        }
    }

    private sealed record DocumentItemRow(string Text, HmiItem Item);
}
