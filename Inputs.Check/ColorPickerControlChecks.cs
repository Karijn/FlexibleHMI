using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ColorPickerControl;
using Controls.UI;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager;
using VariabeleManager.Interfaces;
using DrawingColor = System.Drawing.Color;
using PickerBase = ColorPicker.PickerControlBase;

internal static class ColorPickerControlChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("Color", DrawingColor.FromArgb(120, 10, 20, 30));
        var solid = new SolidColorBrush(Colors.Red) { Opacity = 0.4, Transform = new TranslateTransform(2, 3) };
        solid.Freeze();
        variables.Set<Brush>("Brush", solid);
        var gradient = new LinearGradientBrush(Colors.Red, Colors.Blue, 0);
        gradient.Freeze();
        variables.Set<Brush>("Gradient", gradient);
        variables.Set("Device", new StructValue("Device", new Dictionary<string, object?> { ["Color"] = DrawingColor.Blue, ["Brush"] = solid }));
        var services = new ServiceCollection();
        services.AddSingleton<IVariableHandler>(variables);
        var registrator = new ColorPickerRegistrator();
        registrator.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        var resources = new ResourceDictionary();
        registrator.InitializeAddIn(provider, new DataTemplateManager(resources));
        Check(resources.Contains(new DataTemplateKey(typeof(ColorPickerViewModel))) && resources.Contains("ColorPickerMain") && resources.Contains("ColorPickerDetails"), "document and details templates are registered");
        var model = (ColorPickerViewModel)provider.GetRequiredKeyedService<TreeItemNode>("colorpicker");
        Check(provider.GetRequiredKeyedService<TreeItemOption>("colorpicker") is not null, "control is registered in the add-in menu");
        model.OnDocumentItemReattached();
        var details = new ColorPickerDetails { DataContext = model };
        var view = new ColorPickerDocumentView { DataContext = model };
        var stack = new StackPanel(); stack.Children.Add(view); stack.Children.Add(details);
        var window = new Window { Content = stack, Width = 900, Height = 750, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var control = Descendants(view).OfType<ColorPickerControl.ColorPicker>().Single();
            var picker = (SingleColorPicker)control.Content;
            var selector = Descendants(details).OfType<PropertyValueSelector>().Single(item => item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)?.ParentBinding.Path.Path == "ValueProperty");
            Check(selector.Kind == VariabeleValueKind.ColorOrBrush, "source selector accepts color and brush variables");
            var sources = (ComboBox)selector.FindName("SourceSelector");
            Check(sources.Items.Cast<object>().Any(item => item.ToString()!.Contains("Brush")) && sources.Items.Cast<object>().Any(item => item.ToString()!.Contains("Device.Color")), "selector offers brush and struct field sources");
            var dirty = 0;
            model.DocumentDataChanged += (_, _) => dirty++;
            picker.SetCurrentValue(PickerBase.SelectedColorProperty, Color.FromArgb(100, 8, 9, 10)); Pump();
            Check(model.Value == Color.FromArgb(100, 8, 9, 10) && dirty > 0, "direct picker updates the saved color");
            var direct = model.Value;
            sources.SelectedItem = sources.Items.Cast<object>().Single(item => (string?)item.GetType().GetProperty("Name")!.GetValue(item) == "Color");
            Pump();
            Check(model.ValueProperty == "Color" && picker.SelectedColor == Color.FromArgb(120, 10, 20, 30), "source selection binds and displays the drawing color");
            var before = dirty;
            Task.Run(() => variables.Set("Color", DrawingColor.FromArgb(200, 1, 2, 3))).GetAwaiter().GetResult(); Pump();
            Check(picker.SelectedColor == Color.FromArgb(200, 1, 2, 3) && dirty == before, "worker variable changes update without dirtying the document");
            picker.SetCurrentValue(PickerBase.SelectedColorProperty, Color.FromArgb(90, 12, 34, 56)); Pump();
            var color = variables.Get<DrawingColor>("Color");
            Check(color.ToArgb() == DrawingColor.FromArgb(90, 12, 34, 56).ToArgb() && dirty == before, "picker writes the bound color with alpha");
            model.ValueProperty = "Brush"; Pump();
            Check(picker.SelectedColor == Colors.Red, "solid brush color is shown");
            picker.SetCurrentValue(PickerBase.SelectedColorProperty, Colors.Gold); Pump();
            var edited = variables.Get<Brush>("Brush") as SolidColorBrush;
            Check(edited is { IsFrozen: true } && edited.Color == Colors.Gold && edited.Opacity == 0.4 && edited.Transform.Value == solid.Transform.Value && solid.Color == Colors.Red, "solid brush write preserves metadata without mutating original");
            model.ValueProperty = "Device.Color"; Pump();
            picker.SetCurrentValue(PickerBase.SelectedColorProperty, Colors.Green); Pump();
            Check(VariabeleBinding.TryGet<DrawingColor>(variables, "Device.Color", out var fieldColor) && fieldColor.ToArgb() == DrawingColor.FromArgb(255, 0, 128, 0).ToArgb(), "picker writes a color struct field");
            Check(model.GetPropertyReferences().Any(item => item.PropertyName == "Device.Color" && item.RootPropertyName == "Device"), "struct field reference includes its root");
            model.ValueProperty = "Device.Brush"; Pump();
            picker.SetCurrentValue(PickerBase.SelectedColorProperty, Colors.Purple); Pump();
            Check(VariabeleBinding.TryGet<Brush>(variables, "Device.Brush", out var fieldBrush) && fieldBrush is SolidColorBrush fieldSolid && fieldSolid.Color == Colors.Purple && fieldSolid.Opacity == 0.4, "picker writes a solid brush struct field");
            model.ValueProperty = "Gradient"; Pump();
            Check(!model.CanEditValue && !picker.IsEnabled && model.Status.Contains("solid"), "gradient reports unsupported without enabling edits");
            model.Value = Colors.White; Pump();
            Check(ReferenceEquals(variables.Get<Brush>("Gradient"), gradient), "unsupported brush is never replaced");
            model.ValueProperty = "Missing"; Pump();
            Check(!model.CanEditValue && model.Status.Contains("unavailable"), "missing source reports error");
            variables.Set("Missing", 3); Pump();
            Check(!model.CanEditValue, "wrong source type remains invalid");
            variables.Set("Missing", DrawingColor.Pink); Pump();
            Check(model.CanEditValue && picker.SelectedColor == Colors.Pink, "restored source resumes binding");
            var foreign = Task.Run(() => new SolidColorBrush(Colors.Red)).GetAwaiter().GetResult();
            variables.Set<Brush>("Foreign", foreign); model.ValueProperty = "Foreign"; Pump();
            Check(!model.CanEditValue && model.Status.Contains("thread"), "unfrozen foreign-thread brush reports an error");
            model.ValueProperty = ""; Pump();
            Check(model.Value == direct && model.CanEditValue, "returning to direct mode restores the saved color");
            model.ValueProperty = "Color";
            var saved = model.SaveDocumentData();
            var copy = (ColorPickerViewModel)model.Copy();
            Check(copy.ValueProperty == "Color" && copy.SaveDocumentData().GetRawText() == saved.GetRawText(), "binding and direct value survive copy");
            copy.OnDocumentItemDetached();
            var reopened = new ColorPickerViewModel(variables); reopened.LoadDocumentData(saved);
            Check(reopened.ValueProperty == "Color" && reopened.Value == model.Value, "binding restores from document settings");
            var invalid = JsonNode.Parse(saved.GetRawText())!; invalid["DirectValue"] = "invalid color";
            using var invalidDocument = JsonDocument.Parse(invalid.ToJsonString());
            try { reopened.LoadDocumentData(invalidDocument.RootElement); throw new InvalidOperationException("invalid color settings were accepted"); }
            catch (System.IO.InvalidDataException) { }
            Check(reopened.ValueProperty == "Color", "invalid settings preserve previous binding");
            model.OnDocumentItemDetached();
            Task.Run(() => variables.Set("Color", DrawingColor.AliceBlue)).GetAwaiter().GetResult(); Pump();
            Check(model.Value != Colors.AliceBlue, "detached control ignores variable changes");
            model.OnDocumentItemReattached(); Pump();
            Check(model.Value == Colors.AliceBlue, "reattachment applies current variable");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start(); Dispatcher.PushFrame(frame);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
