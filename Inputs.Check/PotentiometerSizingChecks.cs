using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Containers.UI;
using FlexibleHMI.Interfaces;
using Inputs.UI.Potmeter;
using Inputs.UI.Slider;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;

internal static class PotentiometerSizingChecks
{
    private sealed class EditState : INotifyPropertyChanged
    {
        private bool _isEditMode = true;
        public bool IsEditMode { get => _isEditMode; set { _isEditMode = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEditMode))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<GlyphRunDrawing> Glyphs(Drawing drawing)
    {
        if (drawing is GlyphRunDrawing glyph) yield return glyph;
        if (drawing is DrawingGroup group)
            foreach (var child in group.Children)
                foreach (var nested in Glyphs(child)) yield return nested;
    }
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
        variables.Set("level", 50d);
        var services = new ServiceCollection();
        services.AddSingleton<PropertyManager.Interfaces.IVariableHandler>(variables);
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        services.AddSingleton(resources);
        var inputs = new Inputs.UI.AddInRegistrator();
        var containers = new Containers.UI.AddinRegistrator();
        inputs.RegisterAddIn(services); containers.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        inputs.InitializeAddIn(provider, new DataTemplateManager(resources));
        containers.InitializeAddIn(provider, new DataTemplateManager(resources));
        var model = provider.GetRequiredKeyedService<TreeItemNode>("input-potentiometer");
        var type = model.GetType();
        void Set(string name, object value) => type.GetProperty(name)!.SetValue(model, value);
        object Get(string name) => type.GetProperty(name)!.GetValue(model)!;
        Set("PropertyName", "level");
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new PotentiometerView { DataContext = model };
        var details = new PotentiometerDetails { DataContext = model };
        var host = new StackPanel(); host.Children.Add(view);
        var state = new EditState();
        var window = new Window { Width = 900, Height = 750, Content = host, DataContext = state, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var dial = (PotentiometerControl)view.FindName("InputPotentiometer");
            var grip = (Thumb)view.FindName("ResizeGrip");
            var lockEditor = (CheckBox)details.FindName("KeepAspectRatioEditor");
            Check(dial.ActualWidth == 120 && dial.ActualHeight == 120 && grip.IsVisible && lockEditor.IsChecked == true, "legacy size and checked default lock");
            var dirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(60, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(60, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(dial.ActualWidth - 180) < 0.1 && Math.Abs(dial.ActualHeight - 180) < 0.1 && dirty > 0, "locked resize and dirty notification");
            var width = (TextBox)details.FindName("PotentiometerWidthEditor");
            var height = (TextBox)details.FindName("PotentiometerHeightEditor");
            width.Text = "240"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("PotentiometerHeight") - 240) < 0.001, "width editor preserves ratio");
            height.Text = "180"; height.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("PotentiometerWidth") - 180) < 0.001, "height editor preserves ratio");
            lockEditor.IsChecked = false;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(80, 20) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(80, 20, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(dial.ActualWidth - 260) < 0.1 && Math.Abs(dial.ActualHeight - 200) < 0.1, "unlocked resize");
            var background = VisualTreeHelper.GetDrawing(dial).Children.OfType<GeometryDrawing>().First();
            var ellipse = (EllipseGeometry)background.Geometry;
            Check(Math.Abs(ellipse.RadiusX - 126) < 0.1 && Math.Abs(ellipse.RadiusY - 96) < 0.1, "unlocked dial uses both dimensions");
            var update = typeof(PotentiometerControl).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var angle = 45 * Math.PI / 180;
            update.Invoke(dial, [new Point(130 + 126 * Math.Sin(angle), 100 - 96 * Math.Cos(angle))]);
            Check(variables.TryGet<double>("level", out var value) && Math.Abs(value - 200d / 3) < 0.001, "elliptical pointer maps angle correctly");
            Set("ShowScale", true); Pump();
            Check(VisualTreeHelper.GetDrawing(dial).Children.OfType<GeometryDrawing>().Count(item => item.Geometry is LineGeometry) == 12, "scale ticks and pointer remain rendered");
            var labels = Glyphs(VisualTreeHelper.GetDrawing(dial)).ToArray();
            Check(labels.Length > 0 && labels.All(label => Math.Abs(label.GlyphRun.FontRenderingEmSize - 9) < 0.001), "scale text retains its font size");
            Set("BackColor", Colors.Purple); Set("ForeColor", Colors.Gold); Set("BorderColor", Colors.Orange); Pump();
            var drawings = VisualTreeHelper.GetDrawing(dial).Children.OfType<GeometryDrawing>().ToArray();
            Check(drawings.Any(item => item.Geometry is EllipseGeometry && item.Brush is SolidColorBrush fill && fill.Color == Colors.Purple && item.Pen?.Brush is SolidColorBrush borderBrush && borderBrush.Color == Colors.Orange) &&
                drawings.Any(item => item.Geometry is LineGeometry && item.Pen?.Brush is SolidColorBrush brush && brush.Color == Colors.Gold), "resized dial retains color bindings");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains size settings");
            var old = JsonNode.Parse(saved.GetRawText())!.AsObject();
            old.Remove("PotentiometerWidth"); old.Remove("PotentiometerHeight"); old.Remove("PotentiometerKeepAspectRatio");
            using var legacy = JsonDocument.Parse(old.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(legacy.RootElement);
            Check((double)Get("PotentiometerWidth") == 120 && (double)Get("PotentiometerHeight") == 120 && (bool)Get("KeepAspectRatio"), "legacy size and aspect defaults");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved);
            Check(!(bool)Get("KeepAspectRatio") && (double)Get("PotentiometerWidth") == 260, "explicit unlocked settings restore");
            var bad = JsonNode.Parse(saved.GetRawText())!.AsObject(); bad["PotentiometerWidth"] = 0;
            using var invalid = JsonDocument.Parse(bad.ToJsonString());
            var rejected = false;
            try { ((ITreeItemDocumentData)model).LoadDocumentData(invalid.RootElement); }
            catch (System.IO.InvalidDataException) { rejected = true; }
            Check(rejected && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid saved size rejected atomically");
            width.Text = "0"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(width) && (double)Get("PotentiometerWidth") == 260, "invalid editor input rejected");
            state.IsEditMode = false; Pump();
            Check(!grip.IsVisible, "grip hidden outside edit mode");
            host.Children.Remove(view);
            var grid = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 400d);
            grid.GetType().GetProperty("Height")!.SetValue(grid, 300d);
            grid.GetType().GetProperty("RowCount")!.SetValue(grid, 1);
            grid.GetType().GetProperty("ColumnCount")!.SetValue(grid, 1);
            grid.GetType().GetProperty("ShowGrabber")!.SetValue(grid, false);
            grid.Children.Add(model);
            var gridView = new GridContainerView { DataContext = grid }; host.Children.Add(gridView);
            Set("KeepAspectRatio", true); Pump();
            var nested = Descendants(gridView).OfType<PotentiometerView>().Single();
            var layout = (SliderLayout)nested.FindName("ControlLayout");
            dial = (PotentiometerControl)nested.FindName("InputPotentiometer");
            Check(layout.FitCell && Math.Abs(dial.ActualWidth / dial.ActualHeight - 260d / 200) < 0.01 && dial.ActualWidth <= layout.ActualWidth + 0.1 && dial.ActualHeight <= layout.ActualHeight + 0.1, "locked dial fits grid cell");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 100d); Pump();
            Check(dial.ActualWidth <= 100.1 && dial.ActualWidth > 0 && Math.Abs(dial.ActualWidth / dial.ActualHeight - 260d / 200) < 0.01, "locked dial fits narrow cell");
            Set("KeepAspectRatio", false); Pump();
            Check(Math.Abs(dial.ActualWidth - layout.ActualWidth) < 0.1 && Math.Abs(dial.ActualHeight - layout.ActualHeight) < 0.1, "unlocked dial fills cell");
            var previous = dial.ActualWidth;
            grid.GetType().GetProperty("Width")!.SetValue(grid, 600d); Pump();
            Check(dial.ActualWidth > previous + 100, "dial follows live grid resizing");
            state.IsEditMode = true; Pump();
            Check(!((Thumb)nested.FindName("ResizeGrip")).IsVisible, "grid hides standalone grip");
            grid.Children.Remove(model); host.Children.Remove(gridView); host.Children.Add(view); Pump();
            Check(!((SliderLayout)view.FindName("ControlLayout")).FitCell && grip.IsVisible && Math.Abs(((PotentiometerControl)view.FindName("InputPotentiometer")).ActualWidth - 260) < 0.1, "moving outside grid restores standalone size");
            var detailsWindow = new Window { Width = 350, Height = 250, Content = details, ShowInTaskbar = false };
            detailsWindow.Show();
            try { Pump(); var scroll = Descendants(details).OfType<ScrollViewer>().First(); Check(scroll.ScrollableHeight > 0, "details scroll in small panel"); scroll.ScrollToBottom(); Pump(); Check(scroll.VerticalOffset > 0 && lockEditor.IsVisible, "size settings accessible"); }
            finally { detailsWindow.Close(); }
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); window.Close(); }
    }
}
