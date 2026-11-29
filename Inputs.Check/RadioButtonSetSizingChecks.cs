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
using Inputs.UI;
using Inputs.UI.Slider;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;

internal static class RadioButtonSetSizingChecks
{
    private sealed class EditState : INotifyPropertyChanged
    {
        private bool _isEditMode = true;
        public bool IsEditMode { get => _isEditMode; set { _isEditMode = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEditMode))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static void Click(RadioButton button) => typeof(RadioButton).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(button, null);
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
        variables.Set("choice", "One");
        var services = new ServiceCollection();
        services.AddSingleton<PropertyManager.Interfaces.IVariableHandler>(variables);
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        services.AddSingleton(resources);
        var inputs = new AddInRegistrator();
        var containers = new Containers.UI.AddinRegistrator();
        inputs.RegisterAddIn(services); containers.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        inputs.InitializeAddIn(provider, new DataTemplateManager(resources));
        containers.InitializeAddIn(provider, new DataTemplateManager(resources));
        var model = provider.GetRequiredKeyedService<TreeItemNode>("input-radiobuttonset");
        var type = model.GetType();
        void Set(string name, object value) => type.GetProperty(name)!.SetValue(model, value);
        object Get(string name) => type.GetProperty(name)!.GetValue(model)!;
        Set("PropertyName", "choice"); Set("OptionsText", "One\nTwo\nThree\nFour\nFive\nSix\nSeven\nEight\nA very long option label to verify horizontal scrolling");
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new RadioButtonSetView { DataContext = model };
        var details = new InputDetails { DataContext = model };
        var host = new StackPanel(); host.Children.Add(view);
        var state = new EditState();
        var window = new Window { Width = 900, Height = 750, Content = host, DataContext = state, ShowInTaskbar = false };
        var detailsWindow = new Window { Width = 350, Height = 450, Content = details, ShowInTaskbar = false };
        window.Show(); detailsWindow.Show();
        try
        {
            Pump();
            var scroll = (ScrollViewer)view.FindName("OptionsScrollViewer");
            var grip = (Thumb)view.FindName("ResizeGrip");
            var width = Descendants(details).OfType<TextBox>().Single(box => box.Name == "RadioButtonSetWidthEditor");
            var height = Descendants(details).OfType<TextBox>().Single(box => box.Name == "RadioButtonSetHeightEditor");
            var lockEditor = Descendants(details).OfType<CheckBox>().Single(box => box.Name == "RadioButtonSetKeepAspectRatioEditor");
            var buttons = Descendants(view).OfType<RadioButton>().ToArray();
            Check(scroll.ActualWidth == 160 && scroll.ActualHeight == 100 && grip.IsVisible && lockEditor.IsChecked == true, "default radio set size and aspect lock");
            Check(buttons.Length == 9 && buttons[0].IsChecked == true && buttons.Skip(1).All(button => button.IsChecked == false), "initial selection displayed");
            Check(scroll.ScrollableHeight > 0 && scroll.ScrollableWidth > 0, "overflowing options can scroll in both directions");
            scroll.ScrollToBottom(); scroll.ScrollToRightEnd(); Pump();
            Check(scroll.VerticalOffset > 0 && scroll.HorizontalOffset > 0, "overflow can be reached");
            scroll.ScrollToTop(); scroll.ScrollToLeftEnd(); Pump();
            var fontSize = buttons[0].FontSize;
            var dirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(80, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(80, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(scroll.ActualWidth - 240) < 0.1 && Math.Abs(scroll.ActualHeight - 150) < 0.1 && dirty > 0, "locked resize and dirty notification");
            width.Text = "320"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("RadioButtonSetHeight") - 200) < 0.001, "width editor preserves ratio");
            height.Text = "150"; height.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("RadioButtonSetWidth") - 240) < 0.001, "height editor preserves ratio");
            lockEditor.IsChecked = false;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(80, 20) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(80, 20, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(scroll.ActualWidth - 320) < 0.1 && Math.Abs(scroll.ActualHeight - 170) < 0.1 && buttons[0].FontSize == fontSize && buttons[0].LayoutTransform.Value.IsIdentity, "unlocked resize keeps text unscaled");
            var beforeSelection = dirty;
            Click(buttons[1]); Pump();
            Check(variables.TryGet<string>("choice", out var value) && value == "Two" && dirty == beforeSelection && buttons[1].IsChecked == true && buttons[0].IsChecked == false, "selection writes property and updates checks without dirtying settings");
            variables.Set("choice", "Three"); Pump();
            Check(buttons[2].IsChecked == true && buttons[1].IsChecked == false, "radio set follows external changes");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains size settings");
            var old = JsonNode.Parse(saved.GetRawText())!.AsObject();
            old.Remove("RadioButtonSetWidth"); old.Remove("RadioButtonSetHeight"); old.Remove("RadioButtonSetKeepAspectRatio");
            using var legacy = JsonDocument.Parse(old.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(legacy.RootElement);
            Check((double)Get("RadioButtonSetWidth") == 160 && (double)Get("RadioButtonSetHeight") == 100 && (bool)Get("KeepAspectRatio"), "legacy size and aspect defaults");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved); Pump();
            Check(!(bool)Get("KeepAspectRatio") && (double)Get("RadioButtonSetWidth") == 320 && (double)Get("RadioButtonSetHeight") == 170 && Descendants(view).OfType<RadioButton>().Single(button => Equals(button.Content, "Three")).IsChecked == true, "saved settings and selection restore");
            var bad = JsonNode.Parse(saved.GetRawText())!.AsObject(); bad["RadioButtonSetWidth"] = 0; bad["OptionsText"] = "Changed";
            using var invalid = JsonDocument.Parse(bad.ToJsonString());
            var rejected = false;
            try { ((ITreeItemDocumentData)model).LoadDocumentData(invalid.RootElement); }
            catch (System.IO.InvalidDataException) { rejected = true; }
            Check(rejected && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid saved size rejected atomically");
            width.Text = "0"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(width) && (double)Get("RadioButtonSetWidth") == 320, "invalid editor input rejected");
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
            var nested = Descendants(gridView).OfType<RadioButtonSetView>().Single();
            var layout = (SliderLayout)nested.FindName("ControlLayout");
            scroll = (ScrollViewer)nested.FindName("OptionsScrollViewer");
            Check(layout.FitCell && Math.Abs(scroll.ActualWidth / scroll.ActualHeight - 320d / 170) < 0.01 && scroll.ActualWidth <= layout.ActualWidth + 0.1 && scroll.ActualHeight <= layout.ActualHeight + 0.1, "locked radio set fits cell");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 100d); Pump();
            Check(scroll.ActualWidth <= 100.1 && scroll.ActualWidth > 0 && Math.Abs(scroll.ActualWidth / scroll.ActualHeight - 320d / 170) < 0.01 && scroll.ScrollableHeight > 0, "locked radio set fits and scrolls in narrow cell");
            Set("KeepAspectRatio", false); Pump();
            Check(Math.Abs(scroll.ActualWidth - layout.ActualWidth) < 0.1 && Math.Abs(scroll.ActualHeight - layout.ActualHeight) < 0.1, "unlocked radio set fills cell");
            var previous = scroll.ActualWidth;
            grid.GetType().GetProperty("Width")!.SetValue(grid, 600d); Pump();
            Check(scroll.ActualWidth > previous + 100 && Descendants(nested).OfType<RadioButton>().First().FontSize == fontSize, "radio set follows live grid resizing without scaling text");
            state.IsEditMode = true; Pump();
            Check(!((Thumb)nested.FindName("ResizeGrip")).IsVisible, "grid hides standalone grip");
            var gridButton = Descendants(nested).OfType<RadioButton>().Single(button => Equals(button.Content, "Two"));
            Click(gridButton); Pump();
            Check(variables.TryGet<string>("choice", out value) && value == "Two", "selection works in grid");
            grid.Children.Remove(model); host.Children.Remove(gridView); host.Children.Add(view); Pump();
            Check(!((SliderLayout)view.FindName("ControlLayout")).FitCell && grip.IsVisible && Math.Abs(((ScrollViewer)view.FindName("OptionsScrollViewer")).ActualWidth - 320) < 0.1, "moving outside grid restores standalone size");
            variables.Set("choice", "Not an option"); Pump();
            Check(Descendants(view).OfType<RadioButton>().All(button => button.IsChecked == false), "unknown external value clears selection");
            variables.Remove("choice"); Pump();
            Check(!((ItemsControl)view.FindName("InputOptions")).IsEnabled && !string.IsNullOrEmpty((string)Get("Status")), "missing property disables choices and reports status");
            variables.Set("choice", "One"); Pump();
            Check(((ItemsControl)view.FindName("InputOptions")).IsEnabled && Descendants(view).OfType<RadioButton>().Single(button => Equals(button.Content, "One")).IsChecked == true, "restored property re-enables and selects choice");
            foreach (var kind in new[] { "input-checkbox", "input-combobox", "input-onoff" })
            {
                var other = provider.GetRequiredKeyedService<TreeItemNode>(kind);
                Check(!((ITreeItemDocumentData)other).SaveDocumentData().TryGetProperty("RadioButtonSetWidth", out _), $"{kind} omits radio set settings");
                details.DataContext = other; Pump();
                Check(!Descendants(details).OfType<TextBox>().Any(box => box.Name == "RadioButtonSetWidthEditor" && box.IsVisible), $"{kind} hides radio set settings");
            }
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); detailsWindow.Close(); window.Close(); }
    }
}
