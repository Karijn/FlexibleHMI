using System.Collections;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ColorPicker;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class XYCaptionChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i); yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    private static void Edit(PropertyValueSelector selector, string value)
    {
        var editor = (TextBox)selector.FindName("LiteralEditor"); editor.Text = value;
        editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump();
    }
    private static void Select(PropertyValueSelector selector, string value)
    {
        var source = (ComboBox)selector.FindName("SourceSelector");
        source.SelectedItem = source.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == value); Pump();
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var type = typeof(XYControlView).Assembly.GetType("VUMeter.UI.XYControlViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        var life = (IDocumentItemDetached)model; life.OnDocumentItemReattached();
        var view = new XYControlView { DataContext = model };
        var details = new XYControlDetails { DataContext = model, Width = 350 };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false, Foreground = Brushes.White }; window.Show();
        try
        {
            Pump();
            var title = (TextBlock)view.FindName("TitleText"); var subtitle = (TextBlock)view.FindName("SubtitleText");
            Check(title.Text == "XY Control" && subtitle.Text == "" && subtitle.Visibility == Visibility.Collapsed && ((SolidColorBrush)title.Foreground).Color == Colors.White, "legacy caption defaults inherit theme foreground");
            model.Name = "Renamed XY"; Pump(); Check(title.Text == "Renamed XY", "unconfigured title follows name");
            var useTitleColor = (CheckBox)details.FindName("TitleColorEnabled");
            useTitleColor.IsChecked = true; Pump(); Check(((SolidColorBrush)title.Foreground).Color == Colors.Black, "direct default color can be selected explicitly");
            useTitleColor.IsChecked = false; Pump(); Check(((SolidColorBrush)title.Foreground).Color == Colors.White, "theme color can be restored");
            foreach (var (groupName, names) in new[]
            {
                ("SizeGroup", new[] { "PlotWidthEditor", "PlotHeightEditor", "KeepAspectRatioEditor" }),
                ("TitleGroup", new[] { "TitleSelector", "TitleColorSelector", "TitleFontSourceSelector", "TitleFontSelector", "ShowLegendEditor", "LegendPropertyEditor" }),
                ("SubtitleGroup", new[] { "SubtitleSelector", "SubtitleColorSelector", "SubtitleFontSourceSelector", "SubtitleFontSelector" }),
                ("ColorGroup", new[] { "BorderColorSelector", "BorderWidthSelector" }),
                ("AxesGroup", new[] { "MinimumXEditor" }), ("PointsGroup", new[] { "AddPointButton" })
            })
            {
                var group = (Expander)details.FindName(groupName);
                Check(group.IsExpanded && names.All(name => Descendants(group).Contains(details.FindName(name))), groupName + " contains expected controls");
                group.IsExpanded = false; Pump(); Check(!((FrameworkElement)details.FindName(names[0])).IsVisible, groupName + " collapses");
                group.IsExpanded = true; Pump(); Check(((FrameworkElement)details.FindName(names[0])).IsVisible, groupName + " reopens");
            }
            var pointGroup = (Expander)details.FindName("PointsGroup");
            Check(Descendants(pointGroup).OfType<ItemsControl>().Any(item => ReferenceEquals(item.ItemsSource, Get(model, "Points"))), "points remain inside group");
            var points = (IList)Get(model, "Points");
            ((IInvokeProvider)new ButtonAutomationPeer((Button)details.FindName("AddPointButton"))).Invoke(); Pump();
            Check(points.Count == 2, "add point remains functional");
            var added = points[1];
            var remove = Descendants(pointGroup).OfType<Button>().Single(button => Equals(button.Content, "Remove") && ReferenceEquals(button.DataContext, added));
            ((IInvokeProvider)new ButtonAutomationPeer(remove)).Invoke(); Pump();
            Check(points.Count == 1, "remove point remains functional");
            ((CheckBox)details.FindName("ShowLegendEditor")).IsChecked = true; Pump();
            Check((bool)Get(model, "EffectiveShowLegend"), "legend control remains functional");
            var titleSelector = (PropertyValueSelector)details.FindName("TitleSelector"); var subtitleSelector = (PropertyValueSelector)details.FindName("SubtitleSelector");
            var titleColor = (PropertyValueSelector)details.FindName("TitleColorSelector"); var subtitleColor = (PropertyValueSelector)details.FindName("SubtitleColorSelector");
            var titleFont = (PropertyValueSelector)details.FindName("TitleFontSourceSelector"); var subtitleFont = (PropertyValueSelector)details.FindName("SubtitleFontSourceSelector");
            Edit(titleSelector, "Direct title"); Edit(subtitleSelector, "Direct subtitle");
            var fontPicker = (ComboBox)details.FindName("TitleFontSelector");
            var font = fontPicker.Items.Cast<string>().First(item => item != (string)Get(model, "TitleFont")); fontPicker.SelectedItem = font;
            ((SingleColorPicker)titleColor.FindName("ColorEditor")).SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Red);
            ((SingleColorPicker)subtitleColor.FindName("ColorEditor")).SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Blue); Pump();
            Check(title.Text == "Direct title" && subtitle.Text == "Direct subtitle" && subtitle.IsVisible && title.FontFamily.Source == font && ((SolidColorBrush)title.Foreground).Color == Colors.Red && ((SolidColorBrush)subtitle.Foreground).Color == Colors.Blue, "direct captions fonts and colors render");
            variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["title"] = "Bound", ["subtitle"] = "Sub", ["font"] = "Consolas", ["color"] = System.Drawing.Color.Green })); Pump();
            Select(titleSelector, "Property: caption.title"); Select(subtitleSelector, "Property: caption.subtitle");
            foreach (var selector in new[] { titleFont, subtitleFont }) Select(selector, "Property: caption.font");
            foreach (var selector in new[] { titleColor, subtitleColor }) Select(selector, "Property: caption.color");
            Check(title.Text == "Bound" && subtitle.Text == "Sub" && title.FontFamily.Source == "Consolas" && subtitle.FontFamily.Source == "Consolas" && ((SolidColorBrush)title.Foreground).Color == Colors.Green && ((IPropertyUsageProvider)model).GetPropertyReferences().Count(r => r.RootPropertyName == "caption") == 6, "bound struct fields and usage");
            var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            Task.Run(() => variables.TrySetStructField("caption", "title", "Live")).GetAwaiter().GetResult();
            variables.TrySetStructField("caption", "color", System.Drawing.Color.Orange); variables.TrySetStructField("caption", "font", "Arial"); Pump();
            Check(title.Text == "Live" && title.FontFamily.Source == "Arial" && ((SolidColorBrush)subtitle.Foreground).Color == Colors.Orange && dirty == 0, "worker updates render without dirtying");
            life.OnDocumentItemDetached(); variables.TrySetStructField("caption", "title", "Reattached"); Pump(); Check(title.Text == "Live", "detached view ignores updates");
            life.OnDocumentItemReattached(); Pump(); Check(title.Text == "Reattached" && dirty == 0, "reattachment refreshes");
            variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["title"] = 1, ["subtitle"] = false, ["font"] = "", ["color"] = 42 })); Pump();
            Check(title.Text == "Direct title" && subtitle.Text == "Direct subtitle" && title.FontFamily.Source == font && ((SolidColorBrush)title.Foreground).Color == Colors.Red && ((string)Get(model, "TitleStatus")).Length > 0 && ((string)Get(model, "TitleFontStatus")).Length > 0 && ((string)Get(Get(model, "TitleColor"), "Status")).Length > 0, "invalid bound fields report errors and fall back");
            variables.Remove("caption"); Pump(); Check(!titleSelector.IsValid && !titleColor.IsValid && title.Text == "Direct title", "missing bindings remain selected");
            variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["title"] = "Recovered", ["subtitle"] = "Sub", ["font"] = "Consolas", ["color"] = System.Drawing.Color.Green })); Pump();
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains caption settings");
            var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!;
            ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText() && (string)Get(restored, "EffectiveTitle") == "Recovered", "save and load retain bindings");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["SubtitleProperty"] = null;
            using (var bad = JsonDocument.Parse(invalid.ToJsonString())) { var rejected = false; try { ((ITreeItemDocumentData)restored).LoadDocumentData(bad.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; } Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid settings rejected atomically"); }
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject();
            foreach (var name in new[] { "Title", "TitleProperty", "Subtitle", "SubtitleProperty", "TitleFont", "TitleFontProperty", "SubtitleFont", "SubtitleFontProperty", "TitleColor", "SubtitleColor", "TitleColorConfigured", "SubtitleColorConfigured" }) legacy.Remove(name);
            restored.Name = "Old item"; using (var old = JsonDocument.Parse(legacy.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(old.RootElement);
            Check((string)Get(restored, "EffectiveTitle") == "Old item" && (string)Get(restored, "EffectiveSubtitle") == "", "old documents preserve item name");
            foreach (var selector in new[] { titleSelector, subtitleSelector, titleFont, subtitleFont, titleColor, subtitleColor }) Select(selector, "Direct value");
            Check(title.Text == "Direct title" && subtitle.Text == "Direct subtitle" && title.FontFamily.Source == font, "switching restores direct values");
            Edit(titleSelector, ""); Edit(subtitleSelector, ""); Check(title.Text == "" && subtitle.Visibility == Visibility.Collapsed, "empty direct captions supported");
        }
        finally { life.OnDocumentItemDetached(); window.Close(); }
    }
}
