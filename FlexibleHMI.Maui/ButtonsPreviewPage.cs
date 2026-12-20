using FlexibleHMI.DocumentModel;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.Maui;

/// <summary>Interactive preview of saved button state and colors.</summary>
public sealed class ButtonsPreviewPage : ContentPage
{
    private readonly ButtonsControlModel _model;
    private readonly IVariableHandler _variables;
    private readonly Grid _grid = new() { RowSpacing = 4, ColumnSpacing = 4 };
    private readonly Label _status = new();
    private readonly Label _writeStatus = new();
    private bool _attached;

    public ButtonsPreviewPage(string name, ButtonsControlModel model, IVariableHandler variables)
    {
        Title = name;
        _model = model;
        _variables = variables;
        var close = new Button { Text = "Close preview" };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 8,
                Children =
                {
                    close,
                    new Label { Text = "Buttons preview: Brush bindings, relative placement and stretch are not supported. Direct state changes are temporary; bound state changes write to the shared variable store and are not saved." },
                    _status,
                    _writeStatus,
                    _grid
                }
            }
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (!_attached)
        {
            _attached = true;
            _variables.VariableChanged += OnVariableChanged;
        }
        Refresh();
    }

    protected override void OnDisappearing()
    {
        _attached = false;
        _variables.VariableChanged -= OnVariableChanged;
        base.OnDisappearing();
    }

    private void OnVariableChanged(object? sender, VariableChanged e) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (_attached) Refresh();
    });

    private void Refresh()
    {
        var snapshot = _model.Refresh();
        _grid.Children.Clear();
        _grid.RowDefinitions.Clear();
        _grid.ColumnDefinitions.Clear();
        int columns = snapshot.Columns;
        int rows = (snapshot.Channels.Count + columns - 1) / columns;
        for (int i = 0; i < columns; i++) _grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (int i = 0; i < rows; i++) _grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var messages = new List<string>(snapshot.Status);
        for (int i = 0; i < snapshot.Channels.Count; i++)
        {
            int index = i;
            var channel = snapshot.Channels[i];
            messages.AddRange(channel.Status.Select(status => $"{channel.Name}: {status}"));
            var button = new Button { BackgroundColor = ToMauiColor(channel.Color) };
            SemanticProperties.SetDescription(button, $"{channel.Name}, state {channel.State} of {channel.StateCount - 1}");
            button.Clicked += (_, _) =>
            {
                _writeStatus.Text = _model.Press(index) ?? "";
                Refresh();
            };
            var label = new Label
            {
                Text = channel.Name,
                TextColor = channel.TextColor is { } textColor ? ToMauiColor(textColor) : ContrastColor(channel.Color),
                FontFamily = channel.FontFamily,
                FontSize = channel.FontSize,
                FontAttributes = FontAttributes.Bold,
                HorizontalOptions = HorizontalPosition(channel.TextPosition),
                VerticalOptions = VerticalPosition(channel.TextPosition),
                HorizontalTextAlignment = snapshot.TextAlignment switch { "Center" => TextAlignment.Center, "Right" => TextAlignment.End, _ => TextAlignment.Start },
                LineBreakMode = LineBreakMode.WordWrap,
                Margin = new Thickness(14, 6),
                InputTransparent = true
            };
            var cell = new Grid { Children = { button, label } };
            if (channel.ShowLed)
            {
                cell.Children.Add(new Microsoft.Maui.Controls.Shapes.Ellipse
                {
                    WidthRequest = snapshot.LedSize,
                    HeightRequest = snapshot.LedSize,
                    HorizontalOptions = HorizontalPosition(snapshot.LedPosition),
                    VerticalOptions = VerticalPosition(snapshot.LedPosition),
                    Margin = new Thickness(14, 8),
                    Fill = new SolidColorBrush(ToMauiColor(channel.LedColor)),
                    Stroke = new SolidColorBrush(Colors.Black),
                    StrokeThickness = 1,
                    InputTransparent = true
                });
            }
            int row = snapshot.Direction == "Vertical" ? i % rows : i / columns;
            int column = snapshot.Direction == "Vertical" ? i / rows : i % columns;
            _grid.Add(cell, column, row);
        }
        _status.Text = string.Join(Environment.NewLine, messages);
    }

    private static LayoutOptions HorizontalPosition(string position) => position.EndsWith("Left", StringComparison.Ordinal) ? LayoutOptions.Start :
        position.EndsWith("Right", StringComparison.Ordinal) ? LayoutOptions.End : LayoutOptions.Center;

    private static LayoutOptions VerticalPosition(string position) => position.StartsWith("Top", StringComparison.Ordinal) ? LayoutOptions.Start :
        position.StartsWith("Bottom", StringComparison.Ordinal) ? LayoutOptions.End : LayoutOptions.Center;

    private static Color ToMauiColor(System.Drawing.Color color) => Color.FromRgba(color.R, color.G, color.B, color.A);

    private static Color ContrastColor(System.Drawing.Color color)
    {
        double alpha = color.A / 255d;
        double Linear(byte channel)
        {
            double value = (channel * alpha + 255 * (1 - alpha)) / 255d;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
        double luminance = 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
        return luminance > 0.179 ? Colors.Black : Colors.White;
    }
}
