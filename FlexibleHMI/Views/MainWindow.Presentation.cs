using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace FlexibleHMI.Views;

public partial class MainWindow
{
    private bool _presentationMode;
    private bool _fitUpdatePending;
    private double _manualZoom = 1;
    private const double ManualZoomMinimum = 0.1;
    private const double ManualZoomMaximum = 4;
    private WindowState _previousWindowState;
    private WindowStyle _previousWindowStyle;
    private ResizeMode _previousResizeMode;
    private Rect _previousWindowBounds;
    private Thickness _previousLayoutMargin;
    private int _previousTabIndex;

    private void DocumentZoom_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (DocumentScale is not null && ZoomToFit?.IsChecked != true)
            SetDocumentScale(e.NewValue);
    }

    private void ZoomToFit_Changed(object sender, RoutedEventArgs e)
    {
        if (DocumentViewport is null || DocumentZoom is null || ZoomToFit is null) return;
        bool fit = ZoomToFit.IsChecked == true;
        DocumentZoom.IsEnabled = !fit;
        DocumentViewport.HorizontalScrollBarVisibility = fit ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        DocumentViewport.VerticalScrollBarVisibility = fit ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        if (fit)
        {
            _manualZoom = DocumentZoom.Value;
            ScheduleFitZoom();
        }
        else
        {
            DocumentZoom.Value = _manualZoom;
            DocumentZoom.Minimum = ManualZoomMinimum;
            DocumentZoom.Maximum = ManualZoomMaximum;
            SetDocumentScale(DocumentZoom.Value);
        }
    }

    private void DocumentViewport_SizeChanged(object sender, SizeChangedEventArgs e) => ScheduleFitZoom();

    private void DocumentSize_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ViewModels.DocumentSizeViewModel.EffectiveWidth) or nameof(ViewModels.DocumentSizeViewModel.EffectiveHeight))
            ScheduleFitZoom();
    }

    private void ScheduleFitZoom()
    {
        if (ZoomToFit?.IsChecked != true || _fitUpdatePending) return;
        _fitUpdatePending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            _fitUpdatePending = false;
            if (ZoomToFit.IsChecked != true || DataContext is not ViewModels.MainWindowViewModel model) return;
            double width = DocumentViewport.ViewportWidth, height = DocumentViewport.ViewportHeight;
            if (width <= 0 || height <= 0 || !double.IsFinite(width) || !double.IsFinite(height)) return;
            double scale = Math.Min(width / model.DocumentSize.EffectiveWidth, height / model.DocumentSize.EffectiveHeight);
            if (double.IsFinite(scale) && scale > 0)
            {
                DocumentZoom.Minimum = Math.Min(ManualZoomMinimum, scale);
                DocumentZoom.Maximum = Math.Max(ManualZoomMaximum, scale);
                DocumentZoom.Value = scale;
                SetDocumentScale(scale);
            }
        }));
    }

    private void SetDocumentScale(double scale)
    {
        DocumentScale.ScaleX = scale;
        DocumentScale.ScaleY = scale;
    }

    private void FullScreen_Click(object sender, RoutedEventArgs e) => TogglePresentation();

    private void RestoreFullScreenOnStartup(object? sender, EventArgs e)
    {
        ContentRendered -= RestoreFullScreenOnStartup;
        if (!_presentationMode) TogglePresentation();
    }

    private void TogglePresentation()
    {
        if (_presentationMode) { RestoreEditing(); return; }
        Rect monitor;
        try { monitor = GetCurrentMonitorBounds(); }
        catch (Win32Exception ex) { ViewModel.ReportError($"Could not enter full screen: {ex.Message}"); return; }

        _previousWindowState = WindowState;
        _previousWindowStyle = WindowStyle;
        _previousResizeMode = ResizeMode;
        _previousLayoutMargin = WindowLayout.Margin;
        _previousTabIndex = DocumentTabs.SelectedIndex;
        _previousWindowBounds = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
        _presentationMode = true;
        WindowState = WindowState.Normal;
        ViewModel.IsEditMode = false;
        DocumentTabs.SelectedIndex = 0;
        MainDocumentTab.Content = null;
        FullScreenHost.Content = DocumentPanel;
        ZoomToolbar.Visibility = Visibility.Collapsed;
        WindowLayout.Margin = new Thickness(0);
        FullScreenHost.Visibility = Visibility.Visible;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Left = monitor.Left; Top = monitor.Top; Width = monitor.Width; Height = monitor.Height;
        ScheduleFitZoom();
    }

    private void RestoreEditing()
    {
        if (_presentationMode)
        {
            FullScreenHost.Content = null;
            MainDocumentTab.Content = DocumentPanel;
            FullScreenHost.Visibility = Visibility.Collapsed;
            ZoomToolbar.Visibility = Visibility.Visible;
            WindowLayout.Margin = _previousLayoutMargin;
            WindowStyle = _previousWindowStyle;
            ResizeMode = _previousResizeMode;
            Left = _previousWindowBounds.Left; Top = _previousWindowBounds.Top;
            Width = _previousWindowBounds.Width; Height = _previousWindowBounds.Height;
            WindowState = _previousWindowState;
            DocumentTabs.SelectedIndex = _previousTabIndex;
            _presentationMode = false;
            ScheduleFitZoom();
        }
        ViewModel.IsMainContentFullScreen = false;
        ViewModel.IsEditMode = true;
    }

    private void Presentation_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.E && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (!e.IsRepeat) TogglePresentation();
            e.Handled = true;
        }
    }

    private Rect GetCurrentMonitorBounds()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var monitor = MonitorFromWindow(handle, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)) throw new Win32Exception(Marshal.GetLastWin32Error());
        var transform = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var topLeft = transform.Transform(new Point(info.Monitor.Left, info.Monitor.Top));
        var bottomRight = transform.Transform(new Point(info.Monitor.Right, info.Monitor.Bottom));
        return new Rect(topLeft, bottomRight);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo { public int Size; public NativeRect Monitor, Work; public uint Flags; }
    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
