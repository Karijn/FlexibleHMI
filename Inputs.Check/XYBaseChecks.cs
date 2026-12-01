using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Controls;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using VUMeter.UI;

internal static class XYBaseChecks
{
    private sealed class EditState { public bool IsEditMode { get; } = true; }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var type = typeof(XYControlView).Assembly.GetType("VUMeter.UI.XYControlViewModel", true)!;
        var model = (BaseControlViewModel)Activator.CreateInstance(type, variables)!;
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new XYControlView { DataContext = model };
        var details = new XYControlDetails { DataContext = model };
        var host = new StackPanel();
        host.Children.Add(view);
        host.Children.Add(details);
        var window = new Window { Width = 1000, Height = 900, Content = host, ShowInTaskbar = false, DataContext = new EditState() };
        window.Show();
        try
        {
            Pump();
            var plot = Descendants(view).OfType<XYPlot>().Single();
            var grip = (Thumb)view.FindName("ResizeGrip");
            var title = (TextBlock)view.FindName("TitleText");
            Check(Math.Abs(plot.ActualWidth - 200) < 0.1 && Math.Abs(plot.ActualHeight - 100) < 0.1 && !grip.IsVisible, "XY control takes its size from the Global defaults");
            Check(title.Text == "XY Control", "title comes from the base control");
            Check(details.FindName("BaseDetails") is BaseControlDetails && details.FindName("WidthSelector") is null && details.FindName("ShowLegendEditor") is not null, "details embed the base details");

            variables.Set("Global_Width", 300d);
            variables.Set("Global_Height", 150d);
            Pump();
            Check(Math.Abs(plot.ActualWidth - 300) < 0.1 && Math.Abs(plot.ActualHeight - 150) < 0.1, "global size changes drive the plot");

            model.Bindings["Width"].PropertyName = "";
            model.Bindings["Height"].PropertyName = "";
            Pump();
            Check(grip.IsVisible, "resize grip appears once width and height are unbound");
            var dirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(30, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(30, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(model.Width > 0 && model.Height > 0 && dirty > 0, "dragging the grip resizes the base size and dirties the document");

            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(saved.TryGetProperty("Base", out _) && !saved.TryGetProperty("PlotWidth", out _), "settings nest the base control data");
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy keeps all settings");
            using var old = System.Text.Json.JsonDocument.Parse("{\"MinimumX\":-100,\"MaximumX\":100,\"MinimumY\":-100,\"MaximumY\":100,\"Points\":[]}");
            var rejected = false;
            try { ((ITreeItemDocumentData)model).LoadDocumentData(old.RootElement); }
            catch (System.IO.InvalidDataException) { rejected = true; }
            catch (System.Text.Json.JsonException) { rejected = true; }
            Check(rejected && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == saved.GetRawText(), "old-format documents are rejected");
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); window.Close(); }
    }
}
