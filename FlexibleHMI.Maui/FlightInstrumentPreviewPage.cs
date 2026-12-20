using FlexibleHMI.DocumentModel;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.Maui;

/// <summary>Shows a saved instrument using its current variable sources and direct fallback values.</summary>
public sealed class FlightInstrumentPreviewPage : ContentPage
{
    private readonly FlightInstrumentModel _model;
    private readonly IVariableHandler _variables;
    private readonly FlightInstrumentDrawable _drawable = new();
    private readonly GraphicsView _display;
    private readonly Label _status = new();
    private bool _attached;

    public FlightInstrumentPreviewPage(string title, FlightInstrumentModel model, IVariableHandler variables)
    {
        Title = title;
        _model = model;
        _variables = variables;
        _display = new GraphicsView { Drawable = _drawable, HeightRequest = 300, WidthRequest = 300, HorizontalOptions = LayoutOptions.Center };
        var close = new Button { Text = "Close preview" };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 8,
                Children = { close, new Label { Text = "Illustration only; not a certified flight instrument. Saved base appearance and instrument settings editing are not implemented." }, _status, _display }
            }
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (!_attached) { _attached = true; _variables.VariableChanged += VariableChanged; }
        Refresh();
    }

    protected override void OnDisappearing()
    {
        _attached = false;
        _variables.VariableChanged -= VariableChanged;
        base.OnDisappearing();
    }

    private void VariableChanged(object? sender, VariableChanged e) => MainThread.BeginInvokeOnMainThread(() => { if (_attached) Refresh(); });
    private void Refresh()
    {
        var snapshot = _model.Read();
        _drawable.Snapshot = snapshot;
        _status.Text = string.Join(Environment.NewLine, snapshot.Status);
        _display.Invalidate();
    }
}
