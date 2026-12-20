using FlexibleHMI.DocumentModel;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.Maui;

/// <summary>Shows live point data from a saved 2D or 3D viewer.</summary>
public sealed class PointViewerPreviewPage : ContentPage
{
    private readonly PointViewerModel _model;
    private readonly IVariableHandler _variables;
    private readonly PointViewerDrawable _drawable = new();
    private readonly GraphicsView _plot;
    private readonly Label _status = new();
    private bool _attached;

    public PointViewerPreviewPage(string title, PointViewerModel model, IVariableHandler variables)
    {
        Title = title;
        _model = model;
        _variables = variables;
        _plot = new GraphicsView { Drawable = _drawable, HeightRequest = 400, WidthRequest = 400 };
        var close = new Button { Text = "Close preview" };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 16, Spacing = 8, Children =
        {
            close, new Label { Text = "Point viewer preview: saved camera and live sources; camera interaction and editing are not yet supported." }, _status, _plot
        } } };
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
        var snapshot = _model.Read();
        _drawable.Snapshot = snapshot;
        _status.Text = string.Join(Environment.NewLine, snapshot.Status);
        _plot.Invalidate();
    }
}
