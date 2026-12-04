using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using PropertyManager;
using PropertyManager.Interfaces;

internal static class BaseControlBindingChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        variables.Set("text", "Live"); variables.Set("font", "Consolas"); variables.Set("placement", "Below right");
        variables.Set("number", 24); variables.Set("flag", true); variables.Set("color", System.Drawing.Color.FromArgb(128, 1, 2, 3));
        var model = new BaseControlViewModel(variables) { Title = "Fallback", Width = 100, Height = 50 };
        model.OnDocumentItemReattached();
        var view = new BaseControlDocumentView { DataContext = model };
        var details = new BaseControlDetails { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = new ScrollViewer { Content = panel }, Width = 500, Height = 700, ShowInTaskbar = false };
        window.Show();
        try
        {
            int dirty = 0; model.DocumentDataChanged += (_, _) => dirty++;
            foreach (var binding in model.BindingSources)
                binding.PropertyName = binding.Kind switch
                {
                    BaseControlPropertyKind.String => "text",
                    BaseControlPropertyKind.Font => "font",
                    BaseControlPropertyKind.Placement => "placement",
                    BaseControlPropertyKind.Boolean => "flag",
                    BaseControlPropertyKind.Color => "color",
                    _ => "number"
                };
            Pump();
            Check(model.Bindings.Count == 26 && dirty == 26, "all source edits dirty document");
            var control = Descendants(view).OfType<BaseControl>().Single();
            foreach (var binding in model.BindingSources.Where(binding => binding.Name != nameof(BaseControlViewModel.FitToGridCell)))
            {
                var actual = typeof(BaseControl).GetProperty(binding.Name)!.GetValue(control);
                var expected = binding.Kind switch
                {
                    BaseControlPropertyKind.String => (object)"Live",
                    BaseControlPropertyKind.Font => "Consolas",
                    BaseControlPropertyKind.Placement => CaptionPlacement.BelowRight,
                    BaseControlPropertyKind.Boolean => true,
                    BaseControlPropertyKind.Color => Color.FromArgb(128, 1, 2, 3),
                    _ => 24d
                };
                if (actual is FontFamily font) actual = font.Source;
                Check(Equals(actual, expected), binding.Name + " renders property value");
            }
            var selectors = Descendants(details).OfType<PropertyValueSelector>().ToArray();
            Check(selectors.Length == 26, "source selector for each setting");
            foreach (var binding in model.BindingSources)
            {
                var selector = (PropertyValueSelector)details.FindName((binding.Name == "KeepAspectRatio" ? "KeepAspectRatio" : binding.Name) + "Source");
                var kind = binding.Kind switch
                {
                    BaseControlPropertyKind.String or BaseControlPropertyKind.Font or BaseControlPropertyKind.Placement => PropertyValueKind.String,
                    BaseControlPropertyKind.Boolean => PropertyValueKind.Boolean,
                    BaseControlPropertyKind.Color => PropertyValueKind.Color,
                    _ => PropertyValueKind.Number
                };
                Check(selector.Kind == kind && selector.IsValid && selector.PropertyName == binding.PropertyName && ReferenceEquals(selector.Variables, variables), binding.Name + " selector type and selection");
            }
            var titleSelector = (PropertyValueSelector)details.FindName("TitleSource");
            var choices = (ComboBox)titleSelector.FindName("SourceSelector");
            int selectedIndex = choices.SelectedIndex;
            choices.SelectedIndex = 0; Pump();
            Check(model.Bindings["Title"].PropertyName == "" && control.Title == "Fallback" && titleSelector.IsValid, "selecting direct value restores fallback");
            choices.SelectedIndex = selectedIndex; Pump();
            Check(model.Bindings["Title"].PropertyName == "text" && control.Title == "Live" && dirty == 28, "selecting a property updates model and view");
            variables.Set("text", "Changed"); Pump();
            Check(control.Title == "Changed" && model.Title == "Fallback" && dirty == 28, "live update leaves literal and dirty state alone");
            variables.Set("number", -1d); Pump();
            Check(control.TitleFontSize == model.TitleFontSize && model.Bindings["Width"].Status.Length > 0, "invalid number falls back with status");
            variables.Set("number", 30d); Pump();
            Check(control.Width == 30 && model.Width == 100 && model.Height == 50, "property dimensions do not overwrite literals");
            var defaults = new BaseControlViewModel(variables);
            var expectedSettings = new[] { "TitleFont", "TitleFontSize", "TitlePlacement", "TitleColor", "SubTitleFont", "SubTitleFontSize", "SubTitlePlacement", "SubTitleColor", "BackgroundColor", "DisabledBackgroundColor", "BorderColor", "BorderWidth", "BorderCornerRadius", "SelectedBorderColor", "ErrorBorderColor", "SelectedBorderWidth", "ErrorBorderWidth", "Width", "Height", "KeepAspectRatio" };
            Check(expectedSettings.OrderBy(name => name).SequenceEqual(BaseControlDefaults.Settings.OrderBy(name => name)), "default settings list");
            foreach (var setting in expectedSettings)
            {
                var binding = defaults.Bindings[setting];
                Check(binding.PropertyName == "Global_" + setting && variables.GetVariableNames().Contains(binding.PropertyName) && binding.Status.Length == 0, setting + " binds to a valid default variable");
            }
            Check(defaults.Bindings["Title"].PropertyName == "" && defaults.Bindings["IsEnabled"].PropertyName == "", "unlisted settings stay direct");
            variables.Set("Global_BorderWidth", 7d);
            Check((double)defaults.Bindings["BorderWidth"].Effective == 7d && (double)new BaseControlViewModel(variables).Bindings["BorderWidth"].Effective == 7d, "existing default variables are not overwritten");
            variables.Set("Global_BorderWidth", 1d);
            var dimensions = new BaseControlViewModel(variables) { Width = 100, Height = 50 };
            foreach (var binding in dimensions.BindingSources) binding.PropertyName = "";
            dimensions.Bindings["KeepAspectRatio"].PropertyName = "flag";
            dimensions.Width = 200;
            Check(dimensions.Height == 100, "property-backed aspect lock applies to direct dimensions");
            dimensions.Bindings["Width"].PropertyName = "number";
            dimensions.Height = 75;
            Check(dimensions.Width == 200 && (double)dimensions.Bindings["Width"].Effective == 30, "bound dimensions remain independent of direct edits");
            variables.Remove("text"); Pump();
            Check(control.Title == "Fallback" && model.Bindings["Title"].Status.Length > 0, "removed source falls back");
            variables.Set("text", 3); Pump(); Check(control.Title == "Fallback", "wrong type falls back");
            variables.Set("text", "Restored"); Pump(); Check(control.Title == "Restored", "restored source recovers");
            variables.Set("placement", "0"); Pump(); Check(model.Bindings["TitlePlacement"].Status.Length > 0, "invalid placement rejected");
            variables.Set("placement", "Above center"); Pump(); Check(control.TitlePlacement == CaptionPlacement.AboveCenter, "placement recovers");
            variables.Set("Device", new StructValue("Device", new Dictionary<string, object?> { ["title"] = "Nested" }));
            model.Bindings["Title"].PropertyName = "Device.title"; Pump();
            Check(control.Title == "Nested" && model.GetPropertyReferences().Single(reference => reference.Location == "Title").RootPropertyName == "Device", "struct binding and usage root");
            Check(variables.TrySetStructField("Device", "title", "Nested changed"), "update nested title"); Pump();
            Check(control.Title == "Nested changed", "struct root notifications refresh view");
            var saved = model.SaveDocumentData();
            var copy = (BaseControlViewModel)model.Copy();
            Check(ReferenceEquals(copy.Variables, variables) && copy.SaveDocumentData().GetRawText() == saved.GetRawText(), "copy preserves handler and sources");
            var restored = new BaseControlViewModel(variables); restored.LoadDocumentData(saved);
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText(), "sources persist");
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["PropertySources"]!["Unknown"] = "x";
            try { restored.LoadDocumentData(JsonSerializer.SerializeToElement(invalid)); throw new Exception("invalid source accepted"); }
            catch (System.IO.InvalidDataException) { }
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid source load is atomic");
            invalid.Remove("PropertySources"); restored.LoadDocumentData(JsonSerializer.SerializeToElement(invalid));
            Check(restored.BindingSources.All(binding => binding.PropertyName == ""), "old documents clear sources");
            int notifications = 0; model.Bindings["Title"].PropertyChanged += (_, e) => { if (e.PropertyName == "Effective") notifications++; };
            Task.Run(() => variables.TrySetStructField("Device", "title", "Queued")).GetAwaiter().GetResult();
            model.OnDocumentItemDetached(); Pump(); Check(notifications == 0, "queued update ignored after detach");
            model.OnDocumentItemReattached(); Pump(); Check(control.Title == "Queued" && notifications > 0, "reattach refreshes values");
        }
        finally
        {
            model.OnDocumentItemDetached();
            window.Close();
        }
    }
}
