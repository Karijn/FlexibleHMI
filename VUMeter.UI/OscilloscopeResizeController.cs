using FlexibleHMI.Interfaces;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace VUMeter.UI;

internal interface IPlotSizeSettings
{
    double PlotWidth { get; }
    double PlotHeight { get; }
    bool KeepAspectRatio { get; }
    void SetPlotSize(double width, double height);
}

internal sealed class OscilloscopeResizeController
{
    private readonly UserControl _view;
    private readonly OscilloscopeLayout _layout;
    private readonly Thumb _grip;
    private IPlotSizeSettings? _dragModel;
    private double _initialWidth;
    private double _initialHeight;
    private double _dragWidth;
    private double _dragHeight;
    private XYControlView xYControlView;
    private XYControlLayout plotLayout;
    private Thumb resizeGrip;

    public OscilloscopeResizeController(UserControl view, OscilloscopeLayout layout, Thumb grip)
    {
        _view = view;
        _layout = layout;
        _grip = grip;
        view.Loaded += (_, _) => UpdateHost();
        view.DataContextChanged += (_, _) => { _dragModel = null; UpdateHost(); };
        view.Unloaded += (_, _) => _dragModel = null;
        grip.DragStarted += OnDragStarted;
        grip.DragDelta += OnDragDelta;
        grip.DragCompleted += (_, _) => _dragModel = null;
    }

    public OscilloscopeResizeController(XYControlView xYControlView, XYControlLayout plotLayout, Thumb resizeGrip)
    {
        this.xYControlView = xYControlView;
        this.plotLayout = plotLayout;
        this.resizeGrip = resizeGrip;
    }

    private void UpdateHost()
    {
        var inGrid = _view.DataContext is TreeItemNode node && node.Parent?.Kind == "grid-container";
        _layout.FitCell = inGrid;
        _layout.HorizontalAlignment = inGrid ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
    }

    private void OnDragStarted(object sender, DragStartedEventArgs e)
    {
        _dragModel = _view.DataContext as IPlotSizeSettings;
        if (_dragModel is null || _layout.FitCell || !_grip.IsVisible) { _dragModel = null; return; }
        _initialWidth = _dragModel.PlotWidth;
        _initialHeight = _dragModel.PlotHeight;
        _dragWidth = _dragHeight = 0;
    }

    private void OnDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_dragModel is not { } model || !ReferenceEquals(model, _view.DataContext) || _layout.FitCell || !_grip.IsVisible) return;
        _dragWidth += e.HorizontalChange;
        _dragHeight += e.VerticalChange;
        if (model.KeepAspectRatio)
        {
            var scale = Math.Abs(_dragWidth / _initialWidth) >= Math.Abs(_dragHeight / _initialHeight)
                ? 1 + _dragWidth / _initialWidth : 1 + _dragHeight / _initialHeight;
            scale = Math.Clamp(scale, Math.Max(1 / _initialWidth, 1 / _initialHeight), Math.Min(10000 / _initialWidth, 10000 / _initialHeight));
            model.SetPlotSize(Math.Clamp(_initialWidth * scale, 1, 10000), Math.Clamp(_initialHeight * scale, 1, 10000));
        }
        else
            model.SetPlotSize(Math.Clamp(_initialWidth + _dragWidth, 1, 10000), Math.Clamp(_initialHeight + _dragHeight, 1, 10000));
    }
}
