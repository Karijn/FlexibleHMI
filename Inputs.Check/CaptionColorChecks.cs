using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Containers.UI;
using Controls.UI;
using FlexibleHMI.Interfaces;
using Inputs.UI;
using Inputs.UI.JoyStick;
using Inputs.UI.Potmeter;
using Inputs.UI.Slider;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class CaptionColorChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i); yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static void Select(PropertyValueSelector selector, string label)
    {
        var combo = (ComboBox)selector.FindName("SourceSelector");
        combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == label); Pump();
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var services = new ServiceCollection(); services.AddSingleton<IVariableHandler>(variables);
        new Inputs.UI.AddInRegistrator().RegisterAddIn(services); new Containers.UI.AddinRegistrator().RegisterAddIn(services); new VUMeter.UI.AddinRegistrator().RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        foreach (var (kind, viewType, detailsType) in new[]
        {
            ("input-combobox", typeof(ComboBoxView), typeof(InputDetails)), ("input-checkbox", typeof(CheckBoxView), typeof(InputDetails)),
            ("input-radiobuttonset", typeof(RadioButtonSetView), typeof(InputDetails)), ("input-onoff", typeof(OnOffButtonView), typeof(InputDetails)),
            ("input-joystick", typeof(JoystickView), typeof(JoystickDetails)), ("input-potentiometer", typeof(PotentiometerView), typeof(PotentiometerDetails)),
            ("input-slider", typeof(SliderView), typeof(SliderDetails)), ("grid-container", typeof(GridContainerView), typeof(GridContainerDetails)),
            ("ledbar-vumeter", typeof(LedBarView), typeof(LedBarDetails))
        })
        {
            variables.Set("colors", new StructValue("Colors", new Dictionary<string, object?> { ["title"] = System.Drawing.Color.Blue, ["subtitle"] = System.Drawing.Color.Green }));
            var model = provider.GetRequiredKeyedService<TreeItemNode>(kind);
            var life = (IDocumentItemDetached)model; life.OnDocumentItemReattached();
            var title = Get(model, "Title"); var subtitle = Get(model, "Subtitle");
            title.GetType().GetProperty("Value")!.SetValue(title, "Title"); subtitle.GetType().GetProperty("Value")!.SetValue(subtitle, "Subtitle");
            var view = (FrameworkElement)Activator.CreateInstance(viewType)!; view.DataContext = model;
            var details = (FrameworkElement)Activator.CreateInstance(detailsType)!; details.DataContext = model;
            var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
            var window = new Window { Content = panel, Width = 600, Height = 800, Foreground = Brushes.White, ShowInTaskbar = false }; window.Show();
            try
            {
                Pump();
                var captionView = view is GridContainerView or LedBarView ? view : Descendants(view).OfType<InputCaptionView>().Single(item => !item.IsBelow);
                var titleText = (TextBlock)captionView.FindName("TitleText"); var subtitleText = (TextBlock)captionView.FindName("SubtitleText");
                Check(((SolidColorBrush)titleText.Foreground).Color == Colors.White && ((SolidColorBrush)subtitleText.Foreground).Color == Colors.White, kind + " inherits legacy foreground");
                if (view is GridContainerView)
                {
                    variables.Set("gridText", new StructValue("Text", new Dictionary<string, object?> { ["title"] = "Bound grid", ["subtitle"] = "Bound sub" })); Pump();
                    var titleSelector = (PropertyValueSelector)details.FindName("TitleTextSelector");
                    var subtitleSelector = (PropertyValueSelector)details.FindName("SubtitleTextSelector");
                    Select(titleSelector, "Property: gridText.title"); Select(subtitleSelector, "Property: gridText.subtitle");
                    Check(titleText.Text == "Bound grid" && subtitleText.Text == "Bound sub", "grid captions bind text fields");
                    Check(Task.Run(() => variables.TrySetStructField("gridText", "title", "Live grid")).GetAwaiter().GetResult(), "grid text update succeeds"); Pump();
                    Check(titleText.Text == "Live grid" && ((IPropertyUsageProvider)model).GetPropertyReferences().Count(reference => reference.RootPropertyName == "gridText") == 2, "grid captions update live and report usages");
                    variables.Remove("gridText"); Pump(); Check(titleText.Text == "Title" && ((string)Get(title, "Status")).Length > 0, "grid missing text uses fallback");
                }
                PropertyValueSelector[] selectors;
                if (view is LedBarView or GridContainerView) selectors = [(PropertyValueSelector)details.FindName("TitleColorSelector"), (PropertyValueSelector)details.FindName("SubtitleColorSelector")];
                else selectors = Descendants(details).OfType<PropertyValueSelector>().Where(item => item.Kind == PropertyValueKind.Color).ToArray();
                Check(selectors.Length == 2, kind + " exposes independent color selectors");
                var titleColor = (CaptionColorSource)Get(title, "Color"); var subtitleColor = (CaptionColorSource)Get(subtitle, "Color");
                ((SingleColorPicker)selectors[0].FindName("ColorEditor")).SetCurrentValue(SingleColorPicker.SelectedColorProperty, Colors.Red);
                ((SingleColorPicker)selectors[1].FindName("ColorEditor")).SetCurrentValue(SingleColorPicker.SelectedColorProperty, Colors.Yellow); Pump();
                Check(((SolidColorBrush)titleText.Foreground).Color == Colors.Red && ((SolidColorBrush)subtitleText.Foreground).Color == Colors.Yellow, kind + " direct picker colors render");
                Select(selectors[0], "Property: colors.title"); Select(selectors[1], "Property: colors.subtitle");
                Check(((SolidColorBrush)titleText.Foreground).Color == Colors.Blue && ((SolidColorBrush)subtitleText.Foreground).Color == Colors.Green, kind + " struct colors render");
                Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(reference => reference.RootPropertyName == "colors") == 2, kind + " color references include struct roots");
                var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
                Check(Task.Run(() => variables.TrySetStructField("colors", "title", System.Drawing.Color.Purple)).GetAwaiter().GetResult(), "worker color update"); Pump();
                Check(((SolidColorBrush)titleText.Foreground).Color == Colors.Purple && dirty == 0, kind + " live update does not dirty");
                life.OnDocumentItemDetached(); variables.TrySetStructField("colors", "title", System.Drawing.Color.Orange); Pump();
                Check(((SolidColorBrush)titleText.Foreground).Color == Colors.Purple, kind + " detached update ignored");
                life.OnDocumentItemReattached(); Pump(); Check(((SolidColorBrush)titleText.Foreground).Color == Colors.Orange && dirty == 0, kind + " reattachment refreshes color");
                variables.Set("colors", new StructValue("Colors", new Dictionary<string, object?> { ["title"] = "wrong", ["subtitle"] = false })); Pump();
                Check(((SolidColorBrush)titleText.Foreground).Color == Colors.Red && ((SolidColorBrush)subtitleText.Foreground).Color == Colors.Yellow && titleColor.Status.Length > 0 && subtitleColor.Status.Length > 0, kind + " invalid colors fall back with status");
                variables.Remove("colors"); Pump();
                Check(((SolidColorBrush)titleText.Foreground).Color == Colors.Red && titleColor.Status.Length > 0 && !selectors[0].IsValid && dirty == 0, kind + " missing color falls back without dirtying");
                titleColor.Configured = false; Pump(); Check(((SolidColorBrush)titleText.Foreground).Color == Colors.White, kind + " can inherit foreground");
                var inheritedCopy = model.Copy(); var copiedColor = (CaptionColorSource)Get(Get(inheritedCopy, "Title"), "Color");
                Check(!copiedColor.Configured && copiedColor.PropertyName == "colors.title" && copiedColor.Value == titleColor.Value, kind + " inherited state retains color through copy");
                titleColor.Configured = true; Pump(); Check(((SolidColorBrush)titleText.Foreground).Color == Colors.Red, kind + " restores retained direct color");
                var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
                Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), kind + " copy persists color");
                var restored = provider.GetRequiredKeyedService<TreeItemNode>(kind); ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
                Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), kind + " color persistence roundtrip");
                var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["Title"]!["Color"]!["Value"] = "not-a-color";
                using (var json = JsonDocument.Parse(invalid.ToJsonString())) { var rejected = false; try { ((ITreeItemDocumentData)restored).LoadDocumentData(json.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; } Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), kind + " invalid color rejected atomically"); }
                var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject(); legacy["Title"]!.AsObject().Remove("Color"); legacy["Subtitle"]!.AsObject().Remove("Color");
                using (var json = JsonDocument.Parse(legacy.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(json.RootElement);
                Check(!((CaptionColorSource)Get(Get(restored, "Title"), "Color")).Configured && !((CaptionColorSource)Get(Get(restored, "Subtitle"), "Color")).Configured, kind + " old captions inherit color");
            }
            finally { life.OnDocumentItemDetached(); window.Close(); }
        }
    }
}
