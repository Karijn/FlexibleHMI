using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class BorderWidthChecks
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
        var combo = (ComboBox)selector.FindName("SourceSelector");
        combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == name);
        Pump();
    }
    private static void Edit(PropertyValueSelector selector, string text)
    {
        var box = (TextBox)selector.FindName("LiteralEditor");
        box.Text = text;
        box.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Pump();
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        foreach (var (typeName, view, details, defaultWidth) in new (string, UserControl, UserControl, double)[]
        {
            ("VUMeterViewModel", new VUMeterView(), new VUMeterDetails(), 10),
            ("OscilloscopeViewModel", new OscilloscopeView(), new OscilloscopeDetails(), 1),
            ("XYControlViewModel", new XYControlView(), new XYControlDetails(), 1),
            ("LedBarViewModel", new LedBarView(), new LedBarDetails(), 6)
        })
        {
            var variables = new VariableHandler();
            variables.Set("border", new StructValue("Border", new Dictionary<string, object?> { ["width"] = 3d, ["color"] = System.Drawing.Color.Blue }));
            var type = typeof(VUMeterView).Assembly.GetType("VUMeter.UI." + typeName, true)!;
            var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
            var life = (IDocumentItemDetached)model;
            life.OnDocumentItemReattached();
            view.DataContext = details.DataContext = model;
            details.Width = 350;
            var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
            var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false };
            window.Show();
            try
            {
                Pump();
                var width = Get(model, "BorderWidth");
                var color = Get(model, "BorderColor");
                var group = (Expander)details.FindName("ColorGroup");
                var selector = (PropertyValueSelector)details.FindName("BorderWidthSelector");
                var colorSelector = (PropertyValueSelector)details.FindName("BorderColorSelector");
                double RenderedWidth()
                {
                    if (view is XYControlView)
                        return VisualTreeHelper.GetDrawing(Descendants(view).OfType<XYPlot>().Single()).Children.OfType<GeometryDrawing>().First().Pen!.Thickness;
                    var border = (Border)view.FindName(view is OscilloscopeView ? "PlotBackground" : "MeterBorder");
                    return view is OscilloscopeView ? border.BorderThickness.Left : border.Padding.Left;
                }
                Color RenderedColor()
                {
                    if (view is XYControlView)
                        return ((SolidColorBrush)VisualTreeHelper.GetDrawing(Descendants(view).OfType<XYPlot>().Single()).Children.OfType<GeometryDrawing>().First().Pen!.Brush).Color;
                    var border = (Border)view.FindName(view is OscilloscopeView ? "PlotBackground" : "MeterBorder");
                    return ((SolidColorBrush)(view is OscilloscopeView ? border.BorderBrush : border.Background)).Color;
                }
                Check(group.IsExpanded && Descendants(group).Contains(selector) && Descendants(group).Contains(colorSelector) && selector.Kind == PropertyValueKind.Number, typeName + " grouped selectors");
                Check((double)Get(width, "Effective") == defaultWidth && RenderedWidth() == defaultWidth, typeName + " legacy width renders");
                Edit(selector, "7.5");
                Check((double)Get(width, "Value") == 7.5 && RenderedWidth() == 7.5, typeName + " direct width renders");
                Edit(selector, "-1");
                Check((double)Get(width, "Value") == 7.5 && ((string)Get(width, "Status")).Length > 0, typeName + " invalid direct width retained");
                Edit(selector, "0"); Check(RenderedWidth() == 0, typeName + " zero width renders");
                Edit(selector, "1000"); Check(RenderedWidth() == 1000, typeName + " maximum width renders");
                Edit(selector, "7.5");
                Select(selector, "Property: border.width"); Select(colorSelector, "Property: border.color");
                Check(RenderedWidth() == 3 && ((IPropertyUsageProvider)model).GetPropertyReferences().Count(r => r.RootPropertyName == "border" && (r.Location == "Border width" || r.Location == "Border color")) == 2, typeName + " bound width and color report struct usage");
                var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
                Task.Run(() => variables.TrySetStructField("border", "width", 4.5d)).GetAwaiter().GetResult();
                variables.TrySetStructField("border", "color", System.Drawing.Color.Green); Pump();
                Check(RenderedWidth() == 4.5 && (string)Get(color, "Effective") == "#FF008000" && RenderedColor() == Colors.Green && dirty == 0, typeName + " live updates render without dirtying");
                variables.Set("border", new StructValue("Border", new Dictionary<string, object?> { ["width"] = 6, ["color"] = System.Drawing.Color.Green })); Pump();
                Check(RenderedWidth() == 6, typeName + " integer width is supported");
                variables.Set("border", new StructValue("Border", new Dictionary<string, object?> { ["width"] = 1001d, ["color"] = System.Drawing.Color.Green })); Pump();
                Check(RenderedWidth() == 7.5 && ((string)Get(width, "Status")).Length > 0, typeName + " invalid bound width falls back");
                variables.Remove("border"); Pump();
                Check(!selector.IsValid && RenderedWidth() == 7.5 && ((string)Get(width, "Status")).Length > 0, typeName + " missing binding retained");
                variables.Set("border", new StructValue("Border", new Dictionary<string, object?> { ["width"] = 8d, ["color"] = System.Drawing.Color.Blue })); Pump();
                Check(RenderedWidth() == 8, typeName + " binding recovers");
                life.OnDocumentItemDetached(); variables.TrySetStructField("border", "width", 9d); Pump();
                Check(RenderedWidth() == 8, typeName + " detached width unchanged");
                life.OnDocumentItemReattached(); Pump();
                Check(RenderedWidth() == 9 && dirty == 0, typeName + " reattachment refreshes width");
                var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
                Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), typeName + " copy retains border");
                var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!;
                ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
                Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), typeName + " save and load retain border");
                var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["BorderWidth"]!["Value"] = -1;
                using (var data = JsonDocument.Parse(invalid.ToJsonString()))
                {
                    var rejected = false; try { ((ITreeItemDocumentData)restored).LoadDocumentData(data.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; }
                    Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), typeName + " invalid saved width rejected atomically");
                }
                var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject(); legacy.Remove("BorderWidth");
                using (var old = JsonDocument.Parse(legacy.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(old.RootElement);
                Check((double)Get(Get(restored, "BorderWidth"), "Effective") == defaultWidth, typeName + " old documents use original width");
                Select(selector, "Direct value"); Check(RenderedWidth() == 7.5, typeName + " direct width restored");
                variables.Set("flatWidth", 2d); Pump(); Select(selector, "Property: flatWidth");
                var beforeUpdate = dirty;
                Task.Run(() => variables.Set("flatWidth", 5d)).GetAwaiter().GetResult(); Pump();
                Check(RenderedWidth() == 5 && dirty == beforeUpdate, typeName + " same-type root update renders without dirtying");
                variables.Set("flatWidth", double.NaN); Pump();
                Check(RenderedWidth() == 7.5 && ((string)Get(width, "Status")).Length > 0, typeName + " non-finite width reports fallback");
            }
            finally { life.OnDocumentItemDetached(); window.Close(); }
        }
    }
}
