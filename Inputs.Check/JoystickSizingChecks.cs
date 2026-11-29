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
using Inputs.UI.JoyStick;
using Inputs.UI.Slider;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;

internal static class JoystickSizingChecks
{
    private sealed class EditState : INotifyPropertyChanged
    {
        private bool _isEditMode = true;
        public bool IsEditMode { get => _isEditMode; set { _isEditMode = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEditMode))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }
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
        variables.Set("x", 0d); variables.Set("y", 0d);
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
        var model = provider.GetRequiredKeyedService<TreeItemNode>("input-joystick");
        var type = model.GetType();
        void Set(string name, object value) => type.GetProperty(name)!.SetValue(model, value);
        object Get(string name) => type.GetProperty(name)!.GetValue(model)!;
        Set("PropertyName", "x"); Set("YPropertyName", "y");
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new JoystickView { DataContext = model };
        var details = new JoystickDetails { DataContext = model };
        var host = new StackPanel(); host.Children.Add(view);
        var state = new EditState();
        var window = new Window { Width = 900, Height = 750, Content = host, DataContext = state, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var joystick = (JoystickControl)view.FindName("InputJoystick");
            var grip = (Thumb)view.FindName("ResizeGrip");
            var lockEditor = (CheckBox)details.FindName("KeepAspectRatioEditor");
            Check(joystick.ActualWidth == 160 && joystick.ActualHeight == 160 && grip.IsVisible && lockEditor.IsChecked == true, "legacy size and checked default lock");
            var dirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(40, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(40, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(joystick.ActualWidth - 200) < 0.1 && Math.Abs(joystick.ActualHeight - 200) < 0.1 && dirty > 0, "locked resize and dirty notification");
            var width = (TextBox)details.FindName("JoystickWidthEditor");
            var height = (TextBox)details.FindName("JoystickHeightEditor");
            width.Text = "240"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("JoystickHeight") - 240) < 0.001, "width editor preserves ratio");
            height.Text = "200"; height.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("JoystickWidth") - 200) < 0.001, "height editor preserves ratio");
            lockEditor.IsChecked = false;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(80, 20) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(80, 20, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(joystick.ActualWidth - 280) < 0.1 && Math.Abs(joystick.ActualHeight - 220) < 0.1, "unlocked resize");
            typeof(JoystickControl).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(joystick, [new Point(joystick.ActualWidth - 8, 8)]);
            Check(variables.TryGet<double>("x", out var x) && x == 1 && variables.TryGet<double>("y", out var y) && y == 1, "resized input maps both axes correctly");
            Set("ShowScale", true);
            Pump();
            Check(VisualTreeHelper.GetDrawing(joystick).Children.Count > 10, "scale remains rendered");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains size settings");
            var old = JsonNode.Parse(saved.GetRawText())!.AsObject();
            old.Remove("JoystickWidth"); old.Remove("JoystickHeight"); old.Remove("JoystickKeepAspectRatio");
            using var legacy = JsonDocument.Parse(old.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(legacy.RootElement);
            Check((double)Get("JoystickWidth") == 160 && (double)Get("JoystickHeight") == 160 && (bool)Get("KeepAspectRatio"), "legacy size and aspect defaults");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved);
            Check(!(bool)Get("KeepAspectRatio") && (double)Get("JoystickWidth") == 280, "explicit unlocked settings restore");
            var bad = JsonNode.Parse(saved.GetRawText())!.AsObject(); bad["JoystickWidth"] = 0;
            using var invalid = JsonDocument.Parse(bad.ToJsonString());
            var rejected = false;
            try { ((ITreeItemDocumentData)model).LoadDocumentData(invalid.RootElement); }
            catch (System.IO.InvalidDataException) { rejected = true; }
            Check(rejected && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid saved size rejected atomically");
            width.Text = "0"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(width) && (double)Get("JoystickWidth") == 280, "invalid editor input rejected");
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
            var nested = Descendants(gridView).OfType<JoystickView>().Single();
            var layout = (SliderLayout)nested.FindName("ControlLayout");
            joystick = (JoystickControl)nested.FindName("InputJoystick");
            Check(layout.FitCell && Math.Abs(joystick.ActualWidth / joystick.ActualHeight - 280d / 220) < 0.01 && joystick.ActualWidth <= layout.ActualWidth + 0.1 && joystick.ActualHeight <= layout.ActualHeight + 0.1, "locked joystick fits grid cell");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 100d); Pump();
            Check(joystick.ActualWidth <= 100.1 && joystick.ActualWidth > 0 && Math.Abs(joystick.ActualWidth / joystick.ActualHeight - 280d / 220) < 0.01, "locked joystick fits narrow cell");
            Set("KeepAspectRatio", false); Pump();
            Check(Math.Abs(joystick.ActualWidth - layout.ActualWidth) < 0.1 && Math.Abs(joystick.ActualHeight - layout.ActualHeight) < 0.1, "unlocked joystick fills cell");
            var previous = joystick.ActualWidth;
            grid.GetType().GetProperty("Width")!.SetValue(grid, 600d); Pump();
            Check(joystick.ActualWidth > previous + 100, "joystick follows live grid resizing");
            state.IsEditMode = true; Pump();
            Check(!((Thumb)nested.FindName("ResizeGrip")).IsVisible, "grid hides standalone grip");
            grid.Children.Remove(model); host.Children.Remove(gridView); host.Children.Add(view); Pump();
            Check(!((SliderLayout)view.FindName("ControlLayout")).FitCell && grip.IsVisible && Math.Abs(((JoystickControl)view.FindName("InputJoystick")).ActualWidth - 280) < 0.1, "moving outside grid restores standalone size");
            var detailsWindow = new Window { Width = 350, Height = 250, Content = details, ShowInTaskbar = false };
            detailsWindow.Show();
            try { Pump(); var scroll = Descendants(details).OfType<ScrollViewer>().First(); Check(scroll.ScrollableHeight > 0, "details scroll in small panel"); scroll.ScrollToBottom(); Pump(); Check(scroll.VerticalOffset > 0 && lockEditor.IsVisible, "size settings accessible"); }
            finally { detailsWindow.Close(); }
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); window.Close(); }
    }
}
