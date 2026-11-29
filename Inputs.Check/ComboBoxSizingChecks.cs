using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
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

internal static class ComboBoxSizingChecks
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
        var model = provider.GetRequiredKeyedService<TreeItemNode>("input-combobox");
        var type = model.GetType();
        void Set(string name, object value) => type.GetProperty(name)!.SetValue(model, value);
        object Get(string name) => type.GetProperty(name)!.GetValue(model)!;
        Set("PropertyName", "choice"); Set("OptionsText", "One\nTwo");
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new ComboBoxView { DataContext = model };
        var details = new InputDetails { DataContext = model };
        var host = new StackPanel(); host.Children.Add(view);
        var state = new EditState();
        var window = new Window { Width = 900, Height = 750, Content = host, DataContext = state, ShowInTaskbar = false };
        var detailsWindow = new Window { Width = 350, Height = 450, Content = details, ShowInTaskbar = false };
        window.Show(); detailsWindow.Show();
        try
        {
            Pump();
            var input = (ComboBox)view.FindName("InputComboBox");
            var grip = (Thumb)view.FindName("ResizeGrip");
            var width = Descendants(details).OfType<TextBox>().Single(box => box.Name == "ComboBoxWidthEditor");
            var height = Descendants(details).OfType<TextBox>().Single(box => box.Name == "ComboBoxHeightEditor");
            var lockEditor = Descendants(details).OfType<CheckBox>().Single(box => box.Name == "ComboBoxKeepAspectRatioEditor");
            Check(input.ActualWidth == 200 && input.ActualHeight == 24 && grip.IsVisible && lockEditor.IsChecked == true, "default combo box size and aspect lock");
            Check(Descendants(details).OfType<TextBox>().Any(box => box.Name == "OptionsEditor" && box.IsVisible), "choice settings remain available");
            var gripRight = grip.TranslatePoint(new Point(grip.ActualWidth, 0), input).X;
            Check(gripRight <= input.ActualWidth - 24, "resize grip leaves the dropdown arrow accessible");
            var arrowPoint = input.TranslatePoint(new Point(input.ActualWidth - 10, input.ActualHeight / 2), view);
            var hit = VisualTreeHelper.HitTest(view, arrowPoint)?.VisualHit;
            Check(hit is not null && (ReferenceEquals(hit, input) || Descendants(input).Contains(hit)), "dropdown arrow is hit-testable in edit mode");
            var fontSize = input.FontSize;
            var dirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(100, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(100, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(input.ActualWidth - 300) < 0.1 && Math.Abs(input.ActualHeight - 36) < 0.1 && dirty > 0, "locked resize and dirty notification");
            width.Text = "400"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("ComboBoxHeight") - 48) < 0.001, "width editor preserves ratio");
            height.Text = "36"; height.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("ComboBoxWidth") - 300) < 0.001, "height editor preserves ratio");
            lockEditor.IsChecked = false;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(80, 20) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(80, 20, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(input.ActualWidth - 380) < 0.1 && Math.Abs(input.ActualHeight - 56) < 0.1 && input.FontSize == fontSize && input.LayoutTransform.Value.IsIdentity, "unlocked resize keeps text unscaled");
            var peer = new ComboBoxAutomationPeer(input);
            ((IExpandCollapseProvider)peer).Expand(); Pump();
            Check(input.IsDropDownOpen, "dropdown opens after resizing");
            ((IExpandCollapseProvider)peer).Collapse();
            var beforeSelection = dirty;
            input.SelectedItem = "Two"; Pump();
            Check(variables.TryGet<string>("choice", out var value) && value == "Two" && dirty == beforeSelection, "selection writes property without dirtying settings");
            variables.Set("choice", "One"); Pump();
            Check(Equals(input.SelectedItem, "One"), "combo box follows external changes");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains size settings");
            var old = JsonNode.Parse(saved.GetRawText())!.AsObject();
            old.Remove("ComboBoxWidth"); old.Remove("ComboBoxHeight"); old.Remove("ComboBoxKeepAspectRatio");
            using var legacy = JsonDocument.Parse(old.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(legacy.RootElement);
            Check((double)Get("ComboBoxWidth") == 200 && (double)Get("ComboBoxHeight") == 24 && (bool)Get("KeepAspectRatio"), "legacy size and aspect defaults");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved);
            Check(!(bool)Get("KeepAspectRatio") && (double)Get("ComboBoxWidth") == 380 && (double)Get("ComboBoxHeight") == 56 && Equals(input.SelectedItem, "One"), "saved settings and selection restore");
            Set("KeepAspectRatio", true);
            var defaultHeightEditor = Descendants(details).OfType<CheckBox>().Single(box => box.Name == "ComboBoxKeepDefaultHeightEditor");
            Check(defaultHeightEditor.IsChecked == false, "default height mode is initially disabled");
            var beforeDefaultHeight = dirty;
            defaultHeightEditor.IsChecked = true; Pump();
            Check(dirty > beforeDefaultHeight && input.ActualHeight == 24 && input.ActualWidth == 380 && !height.IsEnabled && !lockEditor.IsEnabled && lockEditor.IsChecked == true, "default height marks document dirty and overrides aspect lock without clearing its preference");
            width.Text = "420"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump();
            Check(input.ActualWidth == 420 && input.ActualHeight == 24 && (double)Get("ComboBoxHeight") == 56, "width editor preserves default and configured heights");
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(30, 50) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(30, 50, false) { RoutedEvent = Thumb.DragCompletedEvent }); Pump();
            Check(input.ActualWidth == 450 && input.ActualHeight == 24 && (double)Get("ComboBoxHeight") == 56, "default height grip changes only width");
            var fixedSaved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(fixedSaved.GetProperty("ComboBoxKeepDefaultHeight").GetBoolean() && ((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == fixedSaved.GetRawText(), "fixed height option survives save and copy");
            defaultHeightEditor.IsChecked = false; Pump();
            Check(input.ActualHeight == 56 && lockEditor.IsEnabled && lockEditor.IsChecked == true && height.IsEnabled, "disabling default height restores configured height and aspect preference");
            ((ITreeItemDocumentData)model).LoadDocumentData(fixedSaved); Pump();
            Check(defaultHeightEditor.IsChecked == true && input.ActualHeight == 24 && !height.IsEnabled, "loading fixed height updates layout and editors");
            var legacyMode = JsonNode.Parse(fixedSaved.GetRawText())!.AsObject(); legacyMode.Remove("ComboBoxKeepDefaultHeight");
            using (var legacyFixed = JsonDocument.Parse(legacyMode.ToJsonString())) ((ITreeItemDocumentData)model).LoadDocumentData(legacyFixed.RootElement);
            Pump();
            Check(defaultHeightEditor.IsChecked == false && input.ActualHeight == 56 && lockEditor.IsChecked == true, "legacy documents leave fixed height disabled");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved); Pump();
            var bad = JsonNode.Parse(saved.GetRawText())!.AsObject(); bad["ComboBoxWidth"] = 0; bad["OptionsText"] = "Changed";
            using var invalid = JsonDocument.Parse(bad.ToJsonString());
            var rejected = false;
            try { ((ITreeItemDocumentData)model).LoadDocumentData(invalid.RootElement); }
            catch (System.IO.InvalidDataException) { rejected = true; }
            Check(rejected && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid saved size rejected atomically");
            width.Text = "0"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(width) && (double)Get("ComboBoxWidth") == 380, "invalid editor input rejected");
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
            var nested = Descendants(gridView).OfType<ComboBoxView>().Single();
            var layout = (SliderLayout)nested.FindName("ControlLayout");
            input = (ComboBox)nested.FindName("InputComboBox");
            Check(layout.FitCell && Math.Abs(input.ActualWidth / input.ActualHeight - 380d / 56) < 0.01 && input.ActualWidth <= layout.ActualWidth + 0.1 && input.ActualHeight <= layout.ActualHeight + 0.1, "locked combo box fits cell");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 100d); Pump();
            Check(input.ActualWidth <= 100.1 && input.ActualWidth > 0 && Math.Abs(input.ActualWidth / input.ActualHeight - 380d / 56) < 0.01, "locked combo box fits narrow cell");
            Set("KeepAspectRatio", false); Pump();
            Check(Math.Abs(input.ActualWidth - layout.ActualWidth) < 0.1 && Math.Abs(input.ActualHeight - layout.ActualHeight) < 0.1, "unlocked combo box fills cell");
            var previous = input.ActualWidth;
            grid.GetType().GetProperty("Width")!.SetValue(grid, 600d); Pump();
            Check(input.ActualWidth > previous + 100 && input.FontSize == fontSize, "combo box follows live grid resizing without scaling text");
            Set("KeepAspectRatio", true); Set("KeepDefaultHeight", true); Pump();
            Check(Math.Abs(input.ActualHeight - 24) < 0.1 && Math.Abs(input.ActualWidth - layout.ActualWidth) < 0.1, "fixed height overrides aspect lock and fills grid width");
            ((IExpandCollapseProvider)new ComboBoxAutomationPeer(input)).Expand(); Pump();
            Check(input.IsDropDownOpen, "dropdown opens at fixed height in grid");
            input.IsDropDownOpen = false;
            input.SelectedItem = "Two"; Pump();
            Check(variables.TryGet<string>("choice", out value) && value == "Two", "selection works at fixed height");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 200d); Pump();
            Check(Math.Abs(input.ActualHeight - 24) < 0.1 && Math.Abs(input.ActualWidth - layout.ActualWidth) < 0.1, "fixed height remains unchanged during grid width changes");
            grid.GetType().GetProperty("Height")!.SetValue(grid, 10d); Pump();
            Check(input.ActualHeight <= 10.1 && input.ActualHeight > 0, "fixed height fits shorter cells");
            grid.GetType().GetProperty("Height")!.SetValue(grid, 300d); Set("KeepDefaultHeight", false); Set("KeepAspectRatio", false); Pump();
            state.IsEditMode = true; Pump();
            Check(!((Thumb)nested.FindName("ResizeGrip")).IsVisible, "grid hides standalone grip");
            ((IExpandCollapseProvider)new ComboBoxAutomationPeer(input)).Expand(); Pump();
            Check(input.IsDropDownOpen, "grid combo box dropdown opens");
            input.IsDropDownOpen = false;
            grid.Children.Remove(model); host.Children.Remove(gridView); host.Children.Add(view); Pump();
            Check(!((SliderLayout)view.FindName("ControlLayout")).FitCell && grip.IsVisible && Math.Abs(((ComboBox)view.FindName("InputComboBox")).ActualWidth - 380) < 0.1, "moving outside grid restores standalone size");
            foreach (var kind in new[] { "input-checkbox", "input-radiobuttonset", "input-onoff" })
            {
                var other = provider.GetRequiredKeyedService<TreeItemNode>(kind);
                Check(!((ITreeItemDocumentData)other).SaveDocumentData().TryGetProperty("ComboBoxWidth", out _), $"{kind} omits combo box settings");
                details.DataContext = other; Pump();
                Check(!Descendants(details).OfType<TextBox>().Any(box => box.Name == "ComboBoxWidthEditor" && box.IsVisible), $"{kind} hides combo box settings");
            }
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); detailsWindow.Close(); window.Close(); }
    }
}
