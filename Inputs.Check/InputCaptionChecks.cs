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

internal static class InputCaptionChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Set(object item, string name, object value) => item.GetType().GetProperty(name)!.SetValue(item, value);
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
    private static void Edit(PropertyValueSelector selector, string value)
    {
        var editor = (TextBox)selector.FindName("LiteralEditor");
        editor.Text = value;
        editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Pump();
    }
    private static void Select(PropertyValueSelector selector, string label)
    {
        var combo = (ComboBox)selector.FindName("SourceSelector");
        combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == label);
        Pump();
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var services = new ServiceCollection();
        services.AddSingleton<IVariableHandler>(variables);
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        services.AddSingleton(resources);
        var inputs = new Inputs.UI.AddInRegistrator();
        var containers = new Containers.UI.AddinRegistrator();
        inputs.RegisterAddIn(services);
        containers.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        inputs.InitializeAddIn(provider, new DataTemplateManager(resources));
        containers.InitializeAddIn(provider, new DataTemplateManager(resources));
        foreach (var (kind, viewType, detailsType) in new[]
        {
            ("input-combobox", typeof(ComboBoxView), typeof(InputDetails)),
            ("input-checkbox", typeof(CheckBoxView), typeof(InputDetails)),
            ("input-radiobuttonset", typeof(RadioButtonSetView), typeof(InputDetails)),
            ("input-onoff", typeof(OnOffButtonView), typeof(InputDetails)),
            ("input-joystick", typeof(JoystickView), typeof(JoystickDetails)),
            ("input-potentiometer", typeof(PotentiometerView), typeof(PotentiometerDetails)),
            ("input-slider", typeof(SliderView), typeof(SliderDetails))
        })
        {
            variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["title"] = "Bound", ["subtitle"] = "Bound subtitle", ["font"] = "Consolas", ["size"] = 22 }));
            var model = provider.GetRequiredKeyedService<TreeItemNode>(kind);
            var life = (IDocumentItemDetached)model;
            life.OnDocumentItemReattached();
            var view = (FrameworkElement)Activator.CreateInstance(viewType)!; view.DataContext = model;
            var details = (FrameworkElement)Activator.CreateInstance(detailsType)!; details.DataContext = model; details.Width = 380;
            var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
            var window = new Window { Content = panel, Width = 600, Height = 800, ShowInTaskbar = false }; window.Show();
            try
            {
                Pump();
                var captions = Descendants(view).OfType<InputCaptionView>().Single(caption => !caption.IsBelow);
                var bottomCaptions = Descendants(view).OfType<InputCaptionView>().Single(caption => caption.IsBelow);
                var titleText = (TextBlock)captions.FindName("TitleText"); var subtitleText = (TextBlock)captions.FindName("SubtitleText");
                var bottomTitle = (TextBlock)bottomCaptions.FindName("TitleText"); var bottomSubtitle = (TextBlock)bottomCaptions.FindName("SubtitleText");
                Check(titleText.Visibility == Visibility.Collapsed && subtitleText.Visibility == Visibility.Collapsed, kind + " legacy captions hidden");
                var editor = Descendants(details).OfType<InputCaptionEditors>().Single();
                var selectors = Descendants(editor).OfType<PropertyValueSelector>().ToArray();
                Check(selectors.Length == 10, kind + " exposes all caption selectors");
                Edit(selectors[0], "Direct title"); Edit(selectors[2], "24");
                Edit(selectors[5], "Direct subtitle"); Edit(selectors[7], "14");
                var pickers = Descendants(editor).OfType<ComboBox>().Where(box => box.ItemsSource is IEnumerable<string> values && !values.Contains("Above left")).ToArray();
                Check(pickers.Length == 2, kind + " provides two font selectors");
                var font = pickers[0].Items.Cast<string>().First(name => name != titleText.FontFamily.Source);
                pickers[0].SelectedItem = font; Pump();
                Check(titleText.Text == "Direct title" && titleText.FontSize == 24 && titleText.FontFamily.Source == font && subtitleText.Text == "Direct subtitle" && subtitleText.FontSize == 14, kind + " direct captions render");
                Edit(selectors[2], "201"); Check(titleText.FontSize == 24 && ((string)Get(Get(model, "Title"), "SizeStatus")).Length > 0, kind + " invalid size rejected");
                Edit(selectors[2], "1"); Check(titleText.FontSize == 1, kind + " minimum font size");
                Edit(selectors[2], "200"); Check(titleText.FontSize == 200, kind + " maximum font size");
                Edit(selectors[2], "24");
                var titleSource = Get(model, "Title"); var subtitleSource = Get(model, "Subtitle");
                foreach (var position in new[] { "Above left", "Above center", "Above right", "Below left", "Below center", "Below right" })
                {
                    Set(titleSource, "Placement", position); Set(subtitleSource, "Placement", position); Pump();
                    var below = position.StartsWith("Below", StringComparison.Ordinal);
                    var alignment = position.EndsWith("left", StringComparison.Ordinal) ? HorizontalAlignment.Left : position.EndsWith("right", StringComparison.Ordinal) ? HorizontalAlignment.Right : HorizontalAlignment.Center;
                    Check((below ? bottomTitle : titleText).Visibility == Visibility.Visible && (below ? bottomSubtitle : subtitleText).Visibility == Visibility.Visible && (below ? titleText : bottomTitle).Visibility == Visibility.Collapsed && (below ? subtitleText : bottomSubtitle).Visibility == Visibility.Collapsed && (below ? bottomTitle : titleText).HorizontalAlignment == alignment && (below ? bottomSubtitle : subtitleText).HorizontalAlignment == alignment, kind + " placement " + position);
                }
                Set(titleSource, "Placement", "Above left"); Set(subtitleSource, "Placement", "Below right"); Pump();
                Check(titleText.IsVisible && bottomSubtitle.IsVisible && !bottomTitle.IsVisible && !subtitleText.IsVisible, kind + " captions can occupy opposite sides");
                Set(subtitleSource, "Placement", "Above left");
                foreach (var (index, field) in new[] { (0, "title"), (1, "font"), (2, "size"), (5, "subtitle"), (6, "font"), (7, "size") }) Select(selectors[index], "Property: caption." + field);
                Check(titleText.Text == "Bound" && subtitleText.Text == "Bound subtitle" && titleText.FontFamily.Source == "Consolas" && subtitleText.FontSize == 22, kind + " bound captions render");
                Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(reference => reference.RootPropertyName == "caption") == 6, kind + " reports all property references");
                variables.Set("position", "Below center"); Pump();
                Select(selectors[4], "Property: position");
                Check(bottomTitle.IsVisible && bottomTitle.HorizontalAlignment == HorizontalAlignment.Center, kind + " bound placement");
                Check(((IPropertyUsageProvider)model).GetPropertyReferences().Any(reference => reference.PropertyName == "position"), kind + " placement usage");
                var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
                Task.Run(() => variables.Set("position", "Above right")).GetAwaiter().GetResult(); Pump();
                Check(titleText.IsVisible && titleText.HorizontalAlignment == HorizontalAlignment.Right && dirty == 0, kind + " live placement update");
                variables.Set("position", "invalid"); Pump();
                Check(titleText.IsVisible && titleText.HorizontalAlignment == HorizontalAlignment.Left && ((string)Get(titleSource, "PlacementStatus")).Length > 0, kind + " invalid placement falls back");
                variables.Remove("position"); Pump();
                Check(titleText.IsVisible && ((string)Get(titleSource, "PlacementStatus")).Length > 0 && !selectors[4].IsValid, kind + " missing placement falls back");
                Check(Task.Run(() => variables.TrySetStructField("caption", "title", "Live")).GetAwaiter().GetResult(), "worker update succeeds");
                Pump(); Check(titleText.Text == "Live" && dirty == 0, kind + " live update does not dirty document");
                life.OnDocumentItemDetached(); variables.TrySetStructField("caption", "title", "Attached"); Pump();
                Check(titleText.Text == "Live", kind + " detached update ignored");
                life.OnDocumentItemReattached(); Pump(); Check(titleText.Text == "Attached" && dirty == 0, kind + " reattachment refreshes caption");
                variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["title"] = 1, ["subtitle"] = false, ["font"] = "", ["size"] = double.NaN })); Pump();
                Check(titleText.Text == "Direct title" && titleText.FontFamily.Source == font && titleText.FontSize == 24 && ((string)Get(Get(model, "Title"), "Status")).Length > 0 && ((string)Get(Get(model, "Title"), "FontStatus")).Length > 0 && ((string)Get(Get(model, "Title"), "SizeStatus")).Length > 0, kind + " invalid bound sources use direct fallback and report errors");
                var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
                Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), kind + " copy retains captions");
                var restored = provider.GetRequiredKeyedService<TreeItemNode>(kind); ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
                Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), kind + " persistence roundtrip");
                var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["Title"]!["Size"] = 0;
                using (var json = JsonDocument.Parse(invalid.ToJsonString())) { var rejected = false; try { ((ITreeItemDocumentData)restored).LoadDocumentData(json.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; } Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), kind + " invalid caption settings rejected atomically"); }
                var olderCaptions = JsonNode.Parse(saved.GetRawText())!.AsObject();
                foreach (var name in new[] { "Title", "Subtitle" }) { olderCaptions[name]!.AsObject().Remove("Placement"); olderCaptions[name]!.AsObject().Remove("PlacementProperty"); }
                using (var json = JsonDocument.Parse(olderCaptions.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(json.RootElement);
                Check((string)Get(Get(restored, "Title"), "Placement") == "Above left" && (string)Get(Get(restored, "Title"), "PlacementProperty") == "", kind + " old caption settings retain placement");
                var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject(); legacy.Remove("Title"); legacy.Remove("Subtitle");
                using (var json = JsonDocument.Parse(legacy.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(json.RootElement);
                Check((string)Get(Get(restored, "Title"), "Effective") == "" && (string)Get(Get(restored, "Subtitle"), "Effective") == "", kind + " legacy settings default to empty captions");
            }
            finally { life.OnDocumentItemDetached(); window.Close(); }

            var grid = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
            Set(grid, "Width", 300d); Set(grid, "Height", 200d); Set(grid, "RowCount", 1); Set(grid, "ColumnCount", 1); Set(grid, "ShowGrabber", false);
            Set(Get(model, "Title"), "PropertyName", ""); Set(Get(model, "Subtitle"), "PropertyName", "");
            grid.Children.Add(model);
            var gridView = new GridContainerView { DataContext = grid };
            var gridWindow = new Window { Content = gridView, Width = 400, Height = 300, ShowInTaskbar = false }; gridWindow.Show();
            try
            {
                Pump();
                var nested = Descendants(gridView).OfType<FrameworkElement>().Single(element => element.GetType() == viewType);
                var captionView = Descendants(nested).OfType<InputCaptionView>().Single(caption => !caption.IsBelow);
                var layout = Descendants(nested).OfType<SliderLayout>().Single();
                var captionsBottom = captionView.TranslatePoint(new Point(0, captionView.ActualHeight), nested).Y;
                var controlTop = layout.TranslatePoint(new Point(), nested).Y;
                Check(layout.FitCell && layout.ActualHeight > 0 && captionsBottom <= controlTop + 0.1 && captionView.ActualHeight > 0, kind + " captions and input fit separately inside grid");
            }
            finally { gridWindow.Close(); grid.Children.Remove(model); }
        }
    }
}
