using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using FlexibleHMI.Interfaces;
using Inputs.UI.Slider;

namespace Inputs.UI;

internal interface IInputSizeSettings
{
    double InputWidth { get; }
    double InputHeight { get; }
    bool KeepAspectRatio { get; }
    void SetSize(double width, double height);
}


internal sealed class JoyStickResizeController
{
    private readonly UserControl _view;
    private readonly JoyStickLayout _layout;
    private readonly Thumb _grip;
    private IInputSizeSettings? _dragModel;
    private double _initialWidth;
    private double _initialHeight;
    private double _dragWidth;
    private double _dragHeight;

    public JoyStickResizeController(UserControl view, JoyStickLayout layout, Thumb grip)
    {
        _view = view;
        _layout = layout;
        _grip = grip;
        view.Loaded += (_, _) => UpdateHost();
        view.DataContextChanged += (_, _) => { _dragModel = null; UpdateHost(); };
        view.Unloaded += (_, _) => _dragModel = null;
        grip.DragStarted += OnResizeStarted;
        grip.DragDelta += OnResizeDelta;
        grip.DragCompleted += (_, _) => _dragModel = null;
    }

    private void UpdateHost()
    {
        var inGrid = _view.DataContext is TreeItemNode node && node.Parent?.Kind == "grid-container";
        _layout.FitCell = inGrid;
        _layout.HorizontalAlignment = inGrid ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
    }

    private void OnResizeStarted(object sender, DragStartedEventArgs e)
    {
        _dragModel = _view.DataContext as IInputSizeSettings;
        if (_dragModel is null || _layout.FitCell || !_grip.IsVisible) { _dragModel = null; return; }
        _initialWidth = _dragModel.InputWidth;
        _initialHeight = _dragModel.InputHeight;
        _dragWidth = _dragHeight = 0;
    }

    private void OnResizeDelta(object sender, DragDeltaEventArgs e)
    {
        if (_dragModel is not { } model || !ReferenceEquals(model, _view.DataContext) || _layout.FitCell || !_grip.IsVisible) return;
        _dragWidth += e.HorizontalChange;
        _dragHeight += e.VerticalChange;
        if (model.KeepAspectRatio)
        {
            var scale = Math.Abs(_dragWidth / _initialWidth) >= Math.Abs(_dragHeight / _initialHeight)
                ? 1 + _dragWidth / _initialWidth : 1 + _dragHeight / _initialHeight;
            scale = Math.Clamp(scale, Math.Max(1 / _initialWidth, 1 / _initialHeight), Math.Min(10000 / _initialWidth, 10000 / _initialHeight));
            model.SetSize(Math.Clamp(_initialWidth * scale, 1, 10000), Math.Clamp(_initialHeight * scale, 1, 10000));
        }
        else model.SetSize(Math.Clamp(_initialWidth + _dragWidth, 1, 10000), Math.Clamp(_initialHeight + _dragHeight, 1, 10000));
    }
}
