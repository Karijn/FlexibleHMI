using System.Collections;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class LedBarAppearanceChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Set(object item, string name, object value) => item.GetType().GetProperty(name)!.SetValue(item, value);
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index); yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    private static void Select(PropertyValueSelector selector, string name)
    {
        var source = (ComboBox)selector.FindName("SourceSelector");
        source.SelectedItem = source.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == name); Pump();
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var vars = new VariableHandler(); vars.Set("level", 50d);
        var type = typeof(LedBarView).Assembly.GetType("VUMeter.UI.LedBarViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, vars)!;
        var life = (IDocumentItemDetached)model; life.OnDocumentItemReattached();
        Set(model, "PropertyName", "level"); Set(model, "FadeMilliseconds", 0d);
        var details = new LedBarDetails { DataContext = model }; var view = new LedBarView { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Width = 900, Height = 1000, Content = panel, ShowInTaskbar = false }; window.Show();
        try
        {
            Pump();
            foreach (var (groupName, childName) in new[] { ("SizeGroup", "WidthSelector"), ("TitleGroup", "TitleSelector"), ("SubtitleGroup", "SubtitleSelector"), ("ColorGroup", "ForegroundColorSelector"), ("ScaleGroup", "SegmentSelector"), ("ColumnsGroup", "ColumnSettingsList") })
            {
                var group = (Expander)details.FindName(groupName); var child = (FrameworkElement)details.FindName(childName);
                Check(group.IsExpanded && Descendants(group).Contains(child), groupName + " contains expected settings");
                group.IsExpanded = false; Pump(); Check(!child.IsVisible, groupName + " collapses"); group.IsExpanded = true; Pump();
            }
            var bar = Descendants(view).OfType<LedBarDisplay>().Single();
            var drawing = () => VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().Select(item => ((SolidColorBrush)item.Brush).Color).ToArray();
            Check(drawing().Take(5).All(color => color == Colors.LimeGreen) && drawing().Skip(5).All(color => color == Colors.DarkGreen), "legacy lit and unlit colors");
            ((ICommand)Get(model, "AddColorStopCommand")).Execute(null); Pump();
            var stops = (IList)Get(model, "ColorStops"); var stop = stops[0]!;
            Set(stop, "Height", 50d); Set(stop, "Color", Colors.Red); Set(model, "BaseColor", Colors.Blue);
            Set(Get(model, "BackgroundColor"), "Value", "Black"); Pump();
            Check(drawing().Take(4).SequenceEqual(new[] { Colors.Blue, Colors.Blue, Colors.Blue, Colors.Blue }) && drawing()[4] == Colors.Red && drawing().Skip(5).All(color => color == Colors.Black), "direct foreground background and stop render");
            vars.Set("appearance", new StructValue("Appearance", new Dictionary<string, object?> { ["fg"] = System.Drawing.Color.Yellow, ["bg"] = System.Drawing.Color.Navy, ["height"] = 30, ["color"] = System.Drawing.Color.Orange })); Pump();
            var fg = (PropertyValueSelector)details.FindName("ForegroundColorSelector"); var bg = (PropertyValueSelector)details.FindName("BackgroundColorSelector");
            var height = Descendants(details).OfType<PropertyValueSelector>().Single(item => item.Kind == PropertyValueKind.Number && ReferenceEquals(item.DataContext, stop));
            var colorSelector = Descendants(details).OfType<PropertyValueSelector>().Single(item => item.Kind == PropertyValueKind.Color && ReferenceEquals(item.DataContext, stop));
            Select(fg, "Property: appearance.fg"); Select(bg, "Property: appearance.bg"); Select(height, "Property: appearance.height"); Select(colorSelector, "Property: appearance.color");
            Check(drawing().Take(2).All(color => color == Colors.Yellow) && drawing().Skip(2).Take(3).All(color => color == Colors.Orange) && drawing().Skip(5).All(color => color == Colors.Navy), "bound colors and height render");
            Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(reference => reference.RootPropertyName == "appearance") == 4, "all sources report struct usage");
            var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            Task.Run(() => vars.TrySetStructField("appearance", "color", System.Drawing.Color.Purple)).GetAwaiter().GetResult();
            vars.TrySetStructField("appearance", "bg", System.Drawing.Color.Gray); vars.TrySetStructField("appearance", "height", 40); Pump();
            Check(drawing()[2] == Colors.Yellow && drawing()[3] == Colors.Purple && drawing()[5] == Colors.Gray && dirty == 0, "worker and live changes update display without dirtying");
            life.OnDocumentItemDetached(); vars.TrySetStructField("appearance", "bg", System.Drawing.Color.White); Pump(); Check(bar.OffColor == Colors.Gray, "detach suppresses color updates");
            life.OnDocumentItemReattached(); Pump(); Check(bar.OffColor == Colors.White && dirty == 0, "reattach refreshes colors");
            vars.Set("appearance", new StructValue("Appearance", new Dictionary<string, object?> { ["fg"] = System.Drawing.Color.Yellow, ["bg"] = System.Drawing.Color.Navy, ["height"] = 30.5, ["color"] = System.Drawing.Color.Orange })); Pump();
            Check((double)Get(stop, "EffectiveHeight") == 30.5 && ((string)Get(stop, "HeightStatus")) == "", "fractional double height is supported");
            vars.TrySetStructField("appearance", "height", 101d); Pump(); Check((double)Get(stop, "EffectiveHeight") == 50 && ((string)Get(stop, "HeightStatus")).Length > 0, "out-of-range bound height uses direct height");
            vars.TrySetStructField("appearance", "height", 5d); Pump();
            var unitType = Get(model, "HeightUnit").GetType(); Set(model, "HeightUnit", Enum.Parse(unitType, "Segment")); Pump();
            Check((double)Get(stop, "Height") == 5 && (double)Get(stop, "EffectiveHeight") == 5 && ((string)Get(stop, "HeightStatus")) == "", "unit switch converts direct fallback and interprets bound value in new units");
            Set(model, "HeightUnit", Enum.Parse(unitType, "Percentage")); Pump(); Check((double)Get(stop, "Height") == 50 && (double)Get(stop, "EffectiveHeight") == 5, "unit switch preserves direct fallback and source value");
            vars.Set("appearance", new StructValue("Appearance", new Dictionary<string, object?> { ["fg"] = 1, ["bg"] = false, ["height"] = double.NaN, ["color"] = "bad" })); Pump();
            Check(drawing()[0] == Colors.Blue && drawing()[4] == Colors.Red && drawing()[5] == Colors.Black && ((string)Get(stop, "HeightStatus")).Length > 0 && ((string)Get(stop, "ColorStatus")).Length > 0 && ((string)Get(Get(model, "ForegroundColor"), "Status")).Length > 0, "invalid bound values report errors and use direct values");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy preserves appearance sources");
            var restored = (TreeItemNode)Activator.CreateInstance(type, vars)!; ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "save and load preserve appearance sources");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["Stops"]![0]!["HeightProperty"] = null;
            using (var bad = JsonDocument.Parse(invalid.ToJsonString())) { var rejected = false; try { ((ITreeItemDocumentData)restored).LoadDocumentData(bad.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; } Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid source settings rejected atomically"); }
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject(); legacy.Remove("ForegroundColorProperty"); legacy.Remove("BackgroundColor"); legacy["Stops"]![0]!.AsObject().Remove("HeightProperty"); legacy["Stops"]![0]!.AsObject().Remove("ColorProperty");
            using (var old = JsonDocument.Parse(legacy.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(old.RootElement);
            Check((Color)Get(restored, "BaseColor") == Colors.Blue && (string)Get(Get(restored, "BackgroundColor"), "Effective") == "DarkGreen" && (string)Get(((IList)Get(restored, "ColorStops"))[0]!, "HeightProperty") == "", "old settings preserve colors and direct stops");
            vars.Remove("appearance"); Pump();
            Check(!fg.IsValid && !height.IsValid && drawing()[0] == Colors.Blue && drawing()[5] == Colors.Black, "missing sources remain selected and use direct values");
            foreach (var selector in new[] { fg, bg, height, colorSelector }) Select(selector, "Direct value");
            Check(drawing()[0] == Colors.Blue && drawing()[4] == Colors.Red && drawing()[5] == Colors.Black && (double)Get(stop, "Height") == 50, "switching to direct restores configured values");
        }
        finally { life.OnDocumentItemDetached(); window.Close(); }
    }
}
