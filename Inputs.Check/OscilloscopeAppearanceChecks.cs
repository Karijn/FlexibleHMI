using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ColorPicker;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class OscilloscopeAppearanceChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    private static void Select(PropertyValueSelector selector, string name)
    {
        var source = (ComboBox)selector.FindName("SourceSelector");
        source.SelectedItem = source.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == name);
        Pump();
    }
    private static Color ColorOf(Brush brush) => ((SolidColorBrush)brush).Color;
    public static void Run()
    {
        var variables = new VariableHandler();
        var type = typeof(OscilloscopeView).Assembly.GetType("VUMeter.UI.OscilloscopeViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new OscilloscopeView { DataContext = model };
        var details = new OscilloscopeDetails { DataContext = model, Width = 350 };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var layout = (OscilloscopeLayout)view.FindName("PlotLayout");
            var title = (TextBlock)view.FindName("TitleText"); var subtitle = (TextBlock)view.FindName("SubtitleText");
            var background = (Border)view.FindName("PlotBackground");
            Check(Descendants(layout).Contains(title) && Descendants(layout).Contains(subtitle) && ColorOf(background.Background) == Colors.Gainsboro && ColorOf(background.BorderBrush) == Colors.Gray, "captions are inside the plot and legacy colors render");
            foreach (var (groupName, names) in new[]
            {
                ("SizeGroup", new[] { "WidthSelector", "HeightSelector", "AspectSelector" }),
                ("TitleGroup", new[] { "TitleSelector", "TitleColorSelector", "TitleFontSourceSelector", "TitleFontSelector", "LegendSelector" }),
                ("SubtitleGroup", new[] { "SubtitleSelector", "SubtitleColorSelector", "SubtitleFontSourceSelector", "SubtitleFontSelector" }),
                ("ColorGroup", new[] { "BackColorSelector", "DisabledBackColorSelector", "BorderColorSelector" }),
                ("ScaleGroup", new[] { "ScaleColorSelector", "ShowScaleSelector", "HorizontalDivisionsSelector", "VerticalDivisionsSelector" }),
                ("TriggerGroup", new[] { "SpeedSelector", "TriggerEnabledSelector", "TriggerSourceSelector", "TriggerLevelSelector", "EdgeSelector" }),
                ("ChannelsGroup", new[] { "AddChannelButton" })
            })
            {
                var group = (Expander)details.FindName(groupName);
                Check(group.IsExpanded && names.All(name => Descendants(group).Contains(details.FindName(name))), groupName + " contains all requested settings");
                group.IsExpanded = false; Pump(); Check(!((FrameworkElement)details.FindName(names[0])).IsVisible, groupName + " collapses");
                group.IsExpanded = true; Pump(); Check(((FrameworkElement)details.FindName(names[0])).IsVisible, groupName + " reopens");
            }
            var titleGroup = (Expander)details.FindName("TitleGroup");
            var subtitleGroup = (Expander)details.FindName("SubtitleGroup");
            titleGroup.IsExpanded = false; Pump();
            Check(((FrameworkElement)details.FindName("SubtitleSelector")).IsVisible && !((FrameworkElement)details.FindName("LegendSelector")).IsVisible, "title and legend collapse independently of subtitle");
            titleGroup.IsExpanded = true; subtitleGroup.IsExpanded = false; Pump();
            Check(((FrameworkElement)details.FindName("TitleSelector")).IsVisible && !((FrameworkElement)details.FindName("SubtitleSelector")).IsVisible, "subtitle collapses independently of title");
            subtitleGroup.IsExpanded = true; Pump();
            var channelsGroup = (Expander)details.FindName("ChannelsGroup");
            var channelBox = Descendants(channelsGroup).OfType<GroupBox>().Single();
            Check(Descendants(channelBox).OfType<PropertyValueSelector>().Count() == 5 && Descendants(channelBox).OfType<Button>().Any(button => Equals(button.Content, "Remove")), "channel controls and remove button are grouped");
            channelsGroup.IsExpanded = false; Pump(); Check(!channelBox.IsVisible, "collapsing channels hides channel controls");
            channelsGroup.IsExpanded = true; Pump(); Check(channelBox.IsVisible, "reopening channels restores channel controls");
            var titleFont = (ComboBox)details.FindName("TitleFontSelector");
            var subtitleFont = (ComboBox)details.FindName("SubtitleFontSelector");
            var selectedFont = titleFont.Items.Cast<string>().First(font => font != (string)Get(model, "TitleFont"));
            var selectedSubtitleFont = (string)Get(model, "SubtitleFont");
            titleFont.SelectedItem = selectedFont;
            var colorNames = new[] { "TitleColor", "SubtitleColor", "BackColor", "DisabledBackColor", "BorderColor" };
            var colors = new[] { Colors.Red, Colors.Blue, Colors.Beige, Colors.DarkGray, Colors.Purple };
            for (var i = 0; i < colorNames.Length; i++)
            {
                var selector = (PropertyValueSelector)details.FindName(colorNames[i] + "Selector");
                ((SingleColorPicker)selector.FindName("ColorEditor")).SetCurrentValue(PickerControlBase.SelectedColorProperty, colors[i]);
            }
            Pump();
            Check(title.FontFamily.Source == selectedFont && subtitle.FontFamily.Source == selectedSubtitleFont && ColorOf(title.Foreground) == Colors.Red && ColorOf(subtitle.Foreground) == Colors.Blue && ColorOf(background.Background) == Colors.Beige && ColorOf(background.BorderBrush) == Colors.Purple, "direct fonts and colors render independently");
            view.IsEnabled = false; Pump(); Check(ColorOf(background.Background) == Colors.DarkGray, "disabled background renders when view is disabled");
            view.IsEnabled = true; Pump(); Check(ColorOf(background.Background) == Colors.Beige, "enabled background is restored");
            variables.Set("appearance", new StructValue("Appearance", new Dictionary<string, object?> { ["font"] = "Consolas", ["color"] = System.Drawing.Color.Green })); Pump();
            var fontSelectors = new[] { (PropertyValueSelector)details.FindName("TitleFontSourceSelector"), (PropertyValueSelector)details.FindName("SubtitleFontSourceSelector") };
            foreach (var selector in fontSelectors) Select(selector, "Property: appearance.font");
            foreach (var name in colorNames) Select((PropertyValueSelector)details.FindName(name + "Selector"), "Property: appearance.color");
            Check(title.FontFamily.Source == "Consolas" && subtitle.FontFamily.Source == "Consolas" && ColorOf(title.Foreground) == Colors.Green && ColorOf(subtitle.Foreground) == Colors.Green && ColorOf(background.Background) == Colors.Green && ColorOf(background.BorderBrush) == Colors.Green && !titleFont.IsVisible && !subtitleFont.IsVisible, "bound struct fields drive fonts and colors");
            view.IsEnabled = false; Pump(); Check(ColorOf(background.Background) == Colors.Green, "disabled background uses its bound color");
            view.IsEnabled = true; Pump();
            Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(reference => reference.RootPropertyName == "appearance") == 7, "all font and color sources report struct property usage");
            var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            panel.Children.Remove(details); Pump();
            Task.Run(() => variables.TrySetStructField("appearance", "color", System.Drawing.Color.Orange)).GetAwaiter().GetResult();
            variables.TrySetStructField("appearance", "font", "Arial"); Pump();
            Check(title.FontFamily.Source == "Arial" && ColorOf(background.Background) == Colors.Orange && ColorOf(title.Foreground) == Colors.Orange && dirty == 0, "live fonts and colors update without details or document changes");
            ((IDocumentItemDetached)model).OnDocumentItemDetached();
            variables.TrySetStructField("appearance", "color", System.Drawing.Color.Pink);
            variables.TrySetStructField("appearance", "font", "Verdana"); Pump();
            Check(ColorOf(background.Background) == Colors.Orange && title.FontFamily.Source == "Arial", "detached oscilloscope ignores appearance updates");
            ((IDocumentItemDetached)model).OnDocumentItemReattached(); Pump();
            Check(ColorOf(background.Background) == Colors.Pink && title.FontFamily.Source == "Verdana" && dirty == 0, "reattachment refreshes appearance");
            panel.Children.Add(details); Pump();
            variables.Set("appearance", new StructValue("Appearance", new Dictionary<string, object?> { ["font"] = "", ["color"] = 42 })); Pump();
            Check(title.FontFamily.Source == selectedFont && subtitle.FontFamily.Source == selectedSubtitleFont && ColorOf(title.Foreground) == Colors.Red && ColorOf(background.Background) == Colors.Beige && ((string)Get(model, "TitleFontStatus")).Length > 0 && ((string)Get(Get(model, "BackColor"), "Status")).Length > 0, "invalid bound appearance reports errors and uses direct values");
            variables.Remove("appearance"); Pump();
            Check(!fontSelectors[0].IsValid && !((PropertyValueSelector)details.FindName("BackColorSelector")).IsValid && ColorOf(background.Background) == Colors.Beige, "missing sources remain selected and use fallback");
            variables.Set("appearance", new StructValue("Appearance", new Dictionary<string, object?> { ["font"] = "Arial", ["color"] = System.Drawing.Color.Green })); Pump();
            Check(title.FontFamily.Source == "Arial" && ColorOf(background.Background) == Colors.Green, "bound appearance recovers");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "appearance survives copy");
            var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!;
            ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText() && (string)Get(restored, "EffectiveTitleFont") == "Arial" && (string)Get(Get(restored, "BackColor"), "Effective") == "#FF008000", "appearance settings survive save and load");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["BackColor"]!["Value"] = "not a color";
            using (var bad = JsonDocument.Parse(invalid.ToJsonString()))
            {
                var rejected = false; try { ((ITreeItemDocumentData)restored).LoadDocumentData(bad.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; }
                Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid appearance is rejected without modifying settings");
            }
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject();
            foreach (var name in new[] { "TitleFont", "TitleFontProperty", "SubtitleFont", "SubtitleFontProperty", "TitleColor", "SubtitleColor", "BackColor", "DisabledBackColor", "BorderColor" }) legacy.Remove(name);
            using (var old = JsonDocument.Parse(legacy.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(old.RootElement);
            Check((string)Get(Get(restored, "BackColor"), "Value") == "Gainsboro" && (string)Get(Get(restored, "DisabledBackColor"), "Value") == "Gainsboro" && (string)Get(Get(restored, "BorderColor"), "Value") == "Gray" && (string)Get(restored, "TitleFont") == SystemFonts.MessageFontFamily.Source, "legacy appearance defaults are restored");
            foreach (var selector in fontSelectors) Select(selector, "Direct value");
            foreach (var name in colorNames) Select((PropertyValueSelector)details.FindName(name + "Selector"), "Direct value");
            Check(title.FontFamily.Source == selectedFont && ColorOf(title.Foreground) == Colors.Red && ColorOf(background.Background) == Colors.Beige, "direct fonts and colors are retained across source switches");
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); window.Close(); }
    }
}
