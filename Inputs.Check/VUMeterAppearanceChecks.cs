using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ColorPicker;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class VUMeterAppearanceChecks
{
    private static object Get(object item, string property) => item.GetType().GetProperty(property)!.GetValue(item)!;
    private static void Set(object item, string property, object value) => item.GetType().GetProperty(property)!.SetValue(item, value);
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
    private static void Select(PropertyValueSelector selector, string name)
    {
        var combo = (ComboBox)selector.FindName("SourceSelector");
        combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == name);
        Pump();
    }
    private static Color ColorOf(Brush brush) => ((SolidColorBrush)brush).Color;

    public static void Run(TreeItemNode model, VariableHandler variables, VUMeterView view, VUMeterDetails details, Panel layout)
    {
        var document = (ITreeItemDocumentData)model;
        var original = document.SaveDocumentData();
        var dirty = 0;
        ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
        var border = (Border)view.FindName("MeterBorder");
        var face = (Grid)view.FindName("MeterFace");
        var marks = (Canvas)view.FindName("ScaleMarks");
        var labels = (Canvas)view.FindName("ScaleLabels");
        Check(ColorOf(border.Background) == Color.FromRgb(0x4a, 0x37, 0x28) && ColorOf(face.Background) == Color.FromRgb(0xf5, 0xe6, 0xc8), "legacy meter colors are preserved");
        Check(marks.Children.OfType<Line>().Count() == 21 && (int)Get(model, "EffectiveScaleSteps") == 20, "default scale has twenty intervals");

        foreach (var name in new[] { "BorderColor", "BackColor", "ScaleColor", "DisabledBackColor" })
        {
            var selector = (PropertyValueSelector)details.FindName(name + "Selector");
            Check(selector.Kind == PropertyValueKind.Color, name + " uses a color selector");
            var picker = (SingleColorPicker)selector.FindName("ColorEditor");
            picker.SetCurrentValue(PickerControlBase.SelectedColorProperty, Color.FromArgb(0x80, 1, 2, 3));
            Pump();
            Check((string)Get(Get(model, name), "Value") == "#80010203", name + " picker retains alpha");
        }
        Check(ColorOf(border.Background) == Color.FromArgb(0x80, 1, 2, 3) && ColorOf(face.Background) == Color.FromArgb(0x80, 1, 2, 3), "direct colors render");
        Check(ColorOf(((Path)marks.Children[0]).Stroke) == Color.FromArgb(0x80, 1, 2, 3), "scale arc uses selected color");
        Check(marks.Children.OfType<Line>().Any(line => ColorOf(line.Stroke) == Colors.Firebrick), "warning zone remains red");
        var disabledPicker = (SingleColorPicker)((PropertyValueSelector)details.FindName("DisabledBackColorSelector")).FindName("ColorEditor");
        disabledPicker.SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Orange);
        view.IsEnabled = false;
        Pump();
        Check(ColorOf(face.Background) == Colors.Orange, "disabled face switches to distinct direct color");
        view.IsEnabled = true;
        Pump();
        Check(ColorOf(face.Background) == Color.FromArgb(0x80, 1, 2, 3), "enabled face restores direct background");
        disabledPicker.SetCurrentValue(PickerControlBase.SelectedColorProperty, Color.FromArgb(0x80, 1, 2, 3));

        variables.Set("meterAppearance", new StructValue("MeterAppearance", new Dictionary<string, object?> { ["color"] = System.Drawing.Color.Blue, ["visible"] = true, ["steps"] = 4 }));
        Pump();
        foreach (var name in new[] { "BorderColor", "BackColor", "ScaleColor", "DisabledBackColor" })
            Select((PropertyValueSelector)details.FindName(name + "Selector"), "Property: meterAppearance.color");
        var show = (PropertyValueSelector)details.FindName("ShowScaleSelector");
        var steps = (PropertyValueSelector)details.FindName("ScaleStepsSelector");
        Select(show, "Property: meterAppearance.visible");
        Select(steps, "Property: meterAppearance.steps");
        Check(marks.Children.OfType<Line>().Count() == 5 && ColorOf(border.Background) == Colors.Blue && ColorOf(((Path)marks.Children[0]).Stroke) == Colors.Blue, "struct sources drive scale and colors");
        view.IsEnabled = false;
        Pump();
        Check(ColorOf(face.Background) == Colors.Blue, "disabled face uses disabled background source");
        view.IsEnabled = true;
        var saved = document.SaveDocumentData();
        Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "appearance and scale copy");
        var references = ((IPropertyUsageProvider)model).GetPropertyReferences().ToArray();
        Check(references.Any(r => r.PropertyName == "meterAppearance.color" && r.RootPropertyName == "meterAppearance") && references.Any(r => r.PropertyName == "meterAppearance.steps") && references.Any(r => r.PropertyName == "meterAppearance.visible"), "new property usages include struct root");
        var before = dirty;
        layout.Children.Remove(details);
        Pump();
        Task.Run(() => variables.TrySetStructField("meterAppearance", "steps", 10)).GetAwaiter().GetResult();
        variables.TrySetStructField("meterAppearance", "visible", false);
        variables.TrySetStructField("meterAppearance", "color", System.Drawing.Color.Green);
        Pump();
        Check(dirty == before && marks.Children.OfType<Line>().Count() == 11 && marks.Visibility == Visibility.Collapsed && ColorOf(border.Background) == Colors.Green, "live struct updates work without settings view or dirtying document");
        variables.TrySetStructField("meterAppearance", "visible", true);
        Pump();
        Check(marks.Visibility == Visibility.Visible && labels.Children.OfType<TextBlock>().Any(label => label.Text.Contains('°') && label.Visibility == Visibility.Visible), "scale returns after live visibility change");
        layout.Children.Add(details);
        Pump();
        variables.Set("meterAppearance", new StructValue("MeterAppearance", new Dictionary<string, object?> { ["steps"] = 50d, ["color"] = System.Drawing.Color.Blue, ["visible"] = true }));
        Pump();
        Check((int)Get(model, "EffectiveScaleSteps") == 50 && marks.Children.OfType<Line>().Count() == 51, "whole double property and maximum steps render");
        variables.Set("meterAppearance", new StructValue("MeterAppearance", new Dictionary<string, object?> { ["steps"] = 2.5d, ["color"] = 42, ["visible"] = 1 }));
        Pump();
        Check((int)Get(model, "EffectiveScaleSteps") == 20 && ((string)Get(model, "ScaleStepsStatus")).Length > 0 && marks.Visibility == Visibility.Collapsed, "invalid scale properties report errors and use documented fallback");
        Check(((string)Get(Get(model, "BorderColor"), "Status")).Length > 0 && ColorOf(border.Background) == Color.FromArgb(0x80, 1, 2, 3), "invalid color reports error and restores direct color");
        variables.Remove("meterAppearance");
        Pump();
        Check(((string)Get(model, "ShowScaleStatus")).Length > 0 && ((string)Get(Get(model, "ScaleColor"), "Status")).Length > 0, "missing sources report errors");
        document.LoadDocumentData(saved);
        Pump();
        Check((string)Get(Get(model, "BackColor"), "PropertyName") == "meterAppearance.color" && (string)Get(model, "ScaleStepsProperty") == "meterAppearance.steps", "saved sources restore even when missing");
        using var legacy = JsonDocument.Parse("{}");
        document.LoadDocumentData(legacy.RootElement);
        Pump();
        Check((bool)Get(model, "ShowScale") && (int)Get(model, "ScaleSteps") == 20 && (string)Get(Get(model, "BackColor"), "PropertyName") == "" && ColorOf(face.Background) == Color.FromRgb(0xf5, 0xe6, 0xc8), "legacy data resets appearance and scale defaults");
        var beforeInvalidLoad = document.SaveDocumentData().GetRawText();
        using var invalid = JsonDocument.Parse("{\"BorderColor\":{\"Value\":\"Red\"},\"BackColor\":{\"Value\":\"invalid\"}}");
        var rejected = false;
        try { document.LoadDocumentData(invalid.RootElement); }
        catch (System.IO.InvalidDataException) { rejected = true; }
        Check(rejected && document.SaveDocumentData().GetRawText() == beforeInvalidLoad, "invalid saved colors are rejected before applying any settings");
        var showEditor = (CheckBox)show.FindName("BooleanEditor");
        showEditor.SetCurrentValue(CheckBox.IsCheckedProperty, false);
        Pump();
        Check(!(bool)Get(model, "ShowScale") && marks.Visibility == Visibility.Collapsed, "direct checkbox hides scale");
        Set(model, "ScaleStepsText", "0");
        Check((int)Get(model, "ScaleSteps") == 20 && ((string)Get(model, "ScaleStepsStatus")).Length > 0, "invalid direct step count is rejected");
        var stepEditor = (TextBox)steps.FindName("LiteralEditor");
        Check(stepEditor.Focus(), "scale step editor receives focus");
        stepEditor.Text = "3";
        Check(((ComboBox)steps.FindName("SourceSelector")).Focus(), "scale step editor commits on focus loss");
        Pump();
        Check((int)Get(model, "ScaleSteps") == 3 && marks.Children.OfType<Line>().Count() == 4, "direct step editor changes rendering while hidden");
        showEditor.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        Pump();
        Check(marks.Visibility == Visibility.Visible && labels.Children.OfType<TextBlock>().Where(label => label.Text.Contains('°')).All(label => label.Visibility == Visibility.Visible), "redrawn hidden labels become visible");
        document.LoadDocumentData(original);
        Pump();
    }
}
