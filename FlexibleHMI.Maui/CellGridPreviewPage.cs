using System.Text.Json;
using FlexibleHMI.DocumentModel;
using Microsoft.Maui.Layouts;
using VariabeleManager.Interfaces;
using VuMeter.Maui;

namespace FlexibleHMI.Maui;

/// <summary>Shows a saved cell grid and the supported controls assigned to its cells.</summary>
public sealed class CellGridPreviewPage : ContentPage
{
    private readonly CellGridModel _model;
    private readonly IVariableHandler _variables;
    private readonly Dictionary<HmiItem, ButtonsControlModel> _buttons = new();
    private readonly Grid _grid = new() { WidthRequest = 600, HeightRequest = 600 };
    private readonly Label _status = new();
    private bool _attached;

    public CellGridPreviewPage(HmiItem item, IVariableHandler variables)
    {
        Title = item.Name;
        _variables = variables;
        _model = CellGridModel.Load(item, variables);
        var close = new Button { Text = "Close preview" };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        Content = new ScrollView
        {
            Orientation = ScrollOrientation.Both,
            Content = new VerticalStackLayout
            {
                Padding = 16, Spacing = 8,
                Children = { close, new Label { Text = "Cell grid preview: simplified buttons and borders; unsupported controls are labeled. Settings are read-only and changes are not saved." }, _status, _grid }
            }
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (!_attached) { _attached = true; _variables.VariableChanged += OnVariableChanged; }
        Refresh();
    }

    protected override void OnDisappearing()
    {
        _attached = false;
        _variables.VariableChanged -= OnVariableChanged;
        base.OnDisappearing();
    }

    private void OnVariableChanged(object? sender, VariableChanged e) => MainThread.BeginInvokeOnMainThread(() => { if (_attached) Refresh(); });

    private void Refresh()
    {
        try
        {
            var snapshot = _model.Read();
            var messages = new List<string>(snapshot.Status);
            _grid.Clear();
            _grid.RowDefinitions.Clear();
            _grid.ColumnDefinitions.Clear();
            foreach (var row in snapshot.RowTracks) _grid.RowDefinitions.Add(new RowDefinition(ToLength(row)));
            foreach (var column in snapshot.ColumnTracks) _grid.ColumnDefinitions.Add(new ColumnDefinition(ToLength(column)));
            if (snapshot.ShowGrid)
            {
                for (int row = 0; row < snapshot.Rows; row++)
                    for (int column = 0; column < snapshot.Columns; column++)
                        _grid.Add(new Border { Stroke = Colors.LightGray, StrokeThickness = 0.5, InputTransparent = true }, column, row);
            }
            foreach (var cell in snapshot.Cells)
            {
                if (cell.Row >= snapshot.Rows || cell.Column >= snapshot.Columns) continue;
                var panel = new FlexLayout
                {
                    Direction = cell.Orientation == "Horizontal" ? FlexDirection.Row : FlexDirection.Column,
                    Wrap = cell.Panel == "Wrap" ? FlexWrap.Wrap : FlexWrap.NoWrap
                };
                foreach (var child in cell.Children) panel.Children.Add(CreateChild(child, messages));
                var inside = new Border
                {
                    Margin = cell.Margin,
                    Padding = cell.Padding,
                    HorizontalOptions = Horizontal(cell.HorizontalAlignment),
                    VerticalOptions = Vertical(cell.VerticalAlignment),
                    BackgroundColor = ToColor(cell.BackgroundColor),
                    Stroke = ToColor(cell.BorderColor),
                    StrokeThickness = snapshot.ShowCellBorders ? cell.BorderWidth : 0,
                    Content = panel
                };
                var outer = new Grid { BackgroundColor = ToColor(cell.OuterColor), Children = { inside } };
                _grid.Add(outer, cell.Column, cell.Row);
                Grid.SetRowSpan(outer, Math.Min(cell.RowSpan, snapshot.Rows - cell.Row));
                Grid.SetColumnSpan(outer, Math.Min(cell.ColumnSpan, snapshot.Columns - cell.Column));
            }
            _status.Text = string.Join(Environment.NewLine, messages.Distinct());
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException or ArgumentException)
        {
            _grid.Clear();
            _status.Text = $"Could not display cell grid: {exception.Message}";
        }
    }

    private View CreateChild(HmiItem child, List<string> messages)
    {
        try
        {
            if (child.Kind == "grid-control")
            {
                var button = new Button { Text = $"Open nested grid: {child.Name}" };
                button.Clicked += async (_, _) =>
                {
                    try { await Navigation.PushModalAsync(new CellGridPreviewPage(child, _variables)); }
                    catch (Exception exception) when (exception is InvalidDataException or JsonException) { _status.Text = $"Could not open '{child.Name}': {exception.Message}"; }
                };
                return button;
            }
            if (child.Kind is not ("buttons-control" or "vu-meter-control") && !FlightInstrumentModel.Supports(child.Kind) && !PointViewerModel.Supports(child.Kind))
                return new Label { Text = $"{child.Name} [{child.Kind}] - not rendered", LineBreakMode = LineBreakMode.WordWrap };
            if (!child.Raw.TryGetProperty("Data", out var data)) throw new InvalidDataException("Missing settings.");
            if (child.Kind == "vu-meter-control")
            {
                var model = VuMeterModel.Load(data, _variables);
                var snapshot = model.Read();
                messages.AddRange(snapshot.Status.Select(message => $"{child.Name}: {message}"));
                messages.AddRange(snapshot.Channels.SelectMany(channel => channel.Status.Select(message => $"{child.Name}/{channel.Name}: {message}")));
                return new VuMeterControl(model, _variables, 160) { WidthRequest = 180, HeightRequest = 180 };
            }
            if (PointViewerModel.Supports(child.Kind))
            {
                var snapshot = PointViewerModel.Load(child.Kind, data, _variables).Read();
                messages.AddRange(snapshot.Status.Select(message => $"{child.Name}: {message}"));
                return new GraphicsView { Drawable = new PointViewerDrawable { Snapshot = snapshot }, WidthRequest = 180, HeightRequest = 180 };
            }
            if (FlightInstrumentModel.Supports(child.Kind))
            {
                var snapshot = FlightInstrumentModel.Load(child.Kind, data, _variables).Read();
                messages.AddRange(snapshot.Status.Select(message => $"{child.Name}: {message}"));
                return new GraphicsView { Drawable = new FlightInstrumentDrawable { Snapshot = snapshot }, WidthRequest = 180, HeightRequest = 180 };
            }
            if (child.Kind == "buttons-control")
            {
                if (!_buttons.TryGetValue(child, out var model)) _buttons.Add(child, model = ButtonsControlModel.Load(data, _variables));
                var snapshot = model.Refresh();
                messages.AddRange(snapshot.Status.Select(message => $"{child.Name}: {message}"));
                var buttons = new Grid { RowSpacing = 2, ColumnSpacing = 2 };
                int columns = Math.Min(snapshot.Columns, snapshot.Channels.Count);
                int rows = (snapshot.Channels.Count + columns - 1) / columns;
                for (int i = 0; i < columns; i++) buttons.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
                for (int i = 0; i < rows; i++) buttons.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                for (int i = 0; i < snapshot.Channels.Count; i++)
                {
                    int index = i;
                    var channel = snapshot.Channels[i];
                    messages.AddRange(channel.Status.Select(message => $"{child.Name}/{channel.Name}: {message}"));
                    var button = new Button { Text = $"{channel.Name} ({channel.State})", BackgroundColor = ToColor(channel.Color) };
                    button.Clicked += (_, _) => { var error = model.Press(index); Refresh(); if (error is not null) _status.Text = error; };
                    int row = snapshot.Direction == "Vertical" ? i % rows : i / columns;
                    int column = snapshot.Direction == "Vertical" ? i / rows : i % columns;
                    buttons.Add(button, column, row);
                }
                return buttons;
            }
            return new Label { Text = $"{child.Name} [{child.Kind}] - not rendered", LineBreakMode = LineBreakMode.WordWrap };
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException or ArgumentException)
        {
            messages.Add($"{child.Name}: {exception.Message}");
            return new Label { Text = $"{child.Name} [{child.Kind}] - invalid settings" };
        }
    }

    private static GridLength ToLength(CellGridTrack track) => track.Kind switch
    {
        CellGridTrackKind.Auto => GridLength.Auto,
        CellGridTrackKind.Star => new GridLength(track.Value, GridUnitType.Star),
        _ => new GridLength(track.Value, GridUnitType.Absolute)
    };
    private static LayoutOptions Horizontal(string value) => value switch { "Left" => LayoutOptions.Start, "Center" => LayoutOptions.Center, "Right" => LayoutOptions.End, _ => LayoutOptions.Fill };
    private static LayoutOptions Vertical(string value) => value switch { "Top" => LayoutOptions.Start, "Center" => LayoutOptions.Center, "Bottom" => LayoutOptions.End, _ => LayoutOptions.Fill };
    private static Color ToColor(System.Drawing.Color value) => Color.FromRgba(value.R, value.G, value.B, value.A);
}
