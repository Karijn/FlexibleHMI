using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Containers.UI;
using Controls.UI;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class MeterCaptionPlacementChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item)!;
    private static void Set(object item, string name, object value) => item.GetType().GetProperty(name)!.SetValue(item, value);
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i); yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    private static void Select(PropertyValueSelector selector, string label)
    {
        var combo = (ComboBox)selector.FindName("SourceSelector");
        combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName") == label);
        Pump();
    }
    private static void CheckPosition(FrameworkElement view, TextBlock caption, FrameworkElement face, string position, string message)
    {
        var location = caption.TranslatePoint(new Point(), view);
        var faceLocation = face.TranslatePoint(new Point(), view);
        var expectedAlignment = position.EndsWith("left", StringComparison.Ordinal) ? HorizontalAlignment.Left : position.EndsWith("right", StringComparison.Ordinal) ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        Check(caption.IsVisible && caption.HorizontalAlignment == expectedAlignment && caption.ActualWidth > 0, message + " is visible and aligned");
        Check(position.StartsWith("Above", StringComparison.Ordinal) ? location.Y + caption.ActualHeight <= faceLocation.Y + 0.1 : location.Y >= faceLocation.Y + face.ActualHeight - 0.1, message + " is outside the face");
        var target = expectedAlignment == HorizontalAlignment.Left ? faceLocation.X : expectedAlignment == HorizontalAlignment.Right ? faceLocation.X + face.ActualWidth - caption.ActualWidth : faceLocation.X + (face.ActualWidth - caption.ActualWidth) / 2;
        Check(Math.Abs(location.X - target) < 1, message + $" aligns with the face (actual {location.X}, expected {target}, face width {face.ActualWidth})");
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var services = new ServiceCollection();
        services.AddSingleton<IVariableHandler>(variables);
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        services.AddSingleton(resources);
        var meters = new VUMeter.UI.AddinRegistrator(); var containers = new Containers.UI.AddinRegistrator();
        meters.RegisterAddIn(services); containers.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        meters.InitializeAddIn(provider, new DataTemplateManager(resources)); containers.InitializeAddIn(provider, new DataTemplateManager(resources));
        foreach (var (modelName, viewType, detailsType, faceName, legacy) in new[]
        {
            ("VUMeterViewModel", typeof(VUMeterView), typeof(VUMeterDetails), "MeterBorder", true),
            ("OscilloscopeViewModel", typeof(OscilloscopeView), typeof(OscilloscopeDetails), "PlotBackground", true),
            ("XYControlViewModel", typeof(XYControlView), typeof(XYControlDetails), "PlotContent", false),
            ("LedBarViewModel", typeof(LedBarView), typeof(LedBarDetails), "MeterBorder", false)
        })
        {
            variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["titlePosition"] = "Below right", ["subtitlePosition"] = "Above center" }));
            var type = typeof(VUMeterView).Assembly.GetType("VUMeter.UI." + modelName, true)!;
            var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
            var life = (IDocumentItemDetached)model; life.OnDocumentItemReattached();
            if (modelName == "LedBarViewModel") { Set(Get(model, "Title"), "Value", "Placement title"); Set(Get(model, "Subtitle"), "Value", "Placement subtitle"); }
            else { Set(model, "Title", "Placement title"); Set(model, "Subtitle", "Placement subtitle"); }
            var view = (FrameworkElement)Activator.CreateInstance(viewType)!; view.DataContext = model;
            var details = (FrameworkElement)Activator.CreateInstance(detailsType)!; details.DataContext = model;
            var panel = new Grid(); panel.ColumnDefinitions.Add(new ColumnDefinition()); panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) }); panel.Children.Add(view); Grid.SetColumn(details, 1); panel.Children.Add(details);
            var window = new Window { Content = panel, Width = 700, Height = 500, ShowInTaskbar = false }; window.Show();
            try
            {
                Pump();
                var title = (TextBlock)view.FindName(legacy ? "ExternalTitleText" : "TitleText");
                var subtitle = (TextBlock)view.FindName(legacy ? "ExternalSubtitleText" : "SubtitleText");
                var face = (FrameworkElement)view.FindName(faceName);
                var titlePlacement = Get(model, "TitlePlacement"); var subtitlePlacement = Get(model, "SubtitlePlacement");
                Check((string)Get(titlePlacement, "Value") == (legacy ? "Original" : "Above left"), modelName + " legacy default");
                var originalTitle = legacy ? (modelName == "VUMeterViewModel" ? ((Canvas)view.FindName("ScaleLabels")).Children.OfType<TextBlock>().Single(item => item.Name == "MeterTitle") : (TextBlock)view.FindName("TitleText")) : null;
                var originalSubtitle = legacy ? (modelName == "VUMeterViewModel" ? ((Canvas)view.FindName("ScaleLabels")).Children.OfType<TextBlock>().Single(item => item.Name == "MeterSubtitle") : (TextBlock)view.FindName("SubtitleText")) : null;
                if (legacy) Check(originalTitle!.IsVisible && originalSubtitle!.IsVisible && !title.IsVisible && !subtitle.IsVisible, modelName + " original captions are shown only inside the plot");
                var titleEditor = (CaptionPlacementEditor)details.FindName("TitlePlacementEditor");
                var subtitleEditor = (CaptionPlacementEditor)details.FindName("SubtitlePlacementEditor");
                var titlePicker = Descendants(titleEditor).OfType<ComboBox>().Single(box => box.ItemsSource is IEnumerable<string> values && values.Contains("Above left"));
                var subtitlePicker = Descendants(subtitleEditor).OfType<ComboBox>().Single(box => box.ItemsSource is IEnumerable<string> values && values.Contains("Above left"));
                foreach (var position in new[] { "Above left", "Above center", "Above right", "Below left", "Below center", "Below right" })
                {
                    titlePicker.SelectedItem = position; subtitlePicker.SelectedItem = position; Pump();
                    if (legacy) Check(!originalTitle!.IsVisible && !originalSubtitle!.IsVisible, modelName + " external placement hides original captions");
                    CheckPosition(view, title, face, position, modelName + " title " + position);
                    CheckPosition(view, subtitle, face, position, modelName + " subtitle " + position);
                    var first = title.TranslatePoint(new Point(), view); var second = subtitle.TranslatePoint(new Point(), view);
                    Check(first.Y + title.ActualHeight <= second.Y + 0.1, modelName + " captions do not overlap");
                }
                titlePicker.SelectedItem = "Above left"; subtitlePicker.SelectedItem = "Below right"; Pump();
                CheckPosition(view, title, face, "Above left", modelName + " mixed title"); CheckPosition(view, subtitle, face, "Below right", modelName + " mixed subtitle");
                var titleSelector = Descendants(titleEditor).OfType<PropertyValueSelector>().Single();
                var subtitleSelector = Descendants(subtitleEditor).OfType<PropertyValueSelector>().Single();
                Select(titleSelector, "Property: caption.titlePosition"); Select(subtitleSelector, "Property: caption.subtitlePosition");
                CheckPosition(view, title, face, "Below right", modelName + " bound title"); CheckPosition(view, subtitle, face, "Above center", modelName + " bound subtitle");
                Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(reference => reference.RootPropertyName == "caption") == 2, modelName + " tracks struct roots");
                var dirty = 0; ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
                Task.Run(() => variables.TrySetStructField("caption", "titlePosition", "above RIGHT")).GetAwaiter().GetResult(); Pump();
                CheckPosition(view, title, face, "Above right", modelName + " worker update"); Check(dirty == 0, modelName + " live update does not dirty");
                life.OnDocumentItemDetached(); variables.TrySetStructField("caption", "titlePosition", "Below center"); Pump();
                Check(title.HorizontalAlignment == HorizontalAlignment.Right, modelName + " detached update ignored");
                life.OnDocumentItemReattached(); Pump(); CheckPosition(view, title, face, "Below center", modelName + " reattached");
                variables.TrySetStructField("caption", "titlePosition", "invalid"); Pump();
                CheckPosition(view, title, face, "Above left", modelName + " invalid fallback"); Check(((string)Get(titlePlacement, "Status")).Length > 0, modelName + " invalid status");
                variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["titlePosition"] = false, ["subtitlePosition"] = "Above center" })); Pump();
                CheckPosition(view, title, face, "Above left", modelName + " wrong-type fallback"); Check(((string)Get(titlePlacement, "Status")).Length > 0, modelName + " wrong-type status");
                variables.Set("caption", new StructValue("Caption", new Dictionary<string, object?> { ["titlePosition"] = " below LEFT ", ["subtitlePosition"] = "Above center" })); Pump();
                CheckPosition(view, title, face, "Below left", modelName + " recovered placement"); Check((string)Get(titlePlacement, "Status") == "" && dirty == 0, modelName + " recovery clears status without dirtying");
                variables.Remove("caption"); Pump(); Check(((string)Get(titlePlacement, "Status")).Length > 0 && !titleSelector.IsValid, modelName + " missing status");
                var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
                Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), modelName + " copy");
                var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!; ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
                Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), modelName + " roundtrip");
                var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject(); invalid["SubtitlePlacement"]!["Value"] = "invalid";
                using (var json = JsonDocument.Parse(invalid.ToJsonString())) { var rejected = false; try { ((ITreeItemDocumentData)restored).LoadDocumentData(json.RootElement); } catch (System.IO.InvalidDataException) { rejected = true; } Check(rejected && ((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), modelName + " invalid load is atomic"); }
                var old = JsonNode.Parse(saved.GetRawText())!.AsObject(); old.Remove("TitlePlacement"); old.Remove("SubtitlePlacement");
                using (var json = JsonDocument.Parse(old.ToJsonString())) ((ITreeItemDocumentData)restored).LoadDocumentData(json.RootElement);
                Check((string)Get(Get(restored, "TitlePlacement"), "Value") == (legacy ? "Original" : "Above left"), modelName + " old document default");
            }
            finally { life.OnDocumentItemDetached(); window.Close(); }

            Set(Get(model, "TitlePlacement"), "PropertyName", ""); Set(Get(model, "SubtitlePlacement"), "PropertyName", "");
            Set(Get(model, "TitlePlacement"), "Value", "Above right"); Set(Get(model, "SubtitlePlacement"), "Value", "Below left");
            var grid = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
            Set(grid, "Width", 300d); Set(grid, "Height", 220d); Set(grid, "RowCount", 1); Set(grid, "ColumnCount", 1); Set(grid, "ShowGrabber", false);
            grid.Children.Add(model); life.OnDocumentItemReattached();
            var gridView = new GridContainerView { DataContext = grid };
            var gridWindow = new Window { Content = gridView, Width = 400, Height = 300, ShowInTaskbar = false }; gridWindow.Show();
            try
            {
                Pump();
                var nested = Descendants(gridView).OfType<FrameworkElement>().Single(element => element.GetType() == viewType);
                var nestedFace = (FrameworkElement)nested.FindName(faceName);
                var nestedTitle = (TextBlock)nested.FindName(legacy ? "ExternalTitleText" : "TitleText");
                var nestedSubtitle = (TextBlock)nested.FindName(legacy ? "ExternalSubtitleText" : "SubtitleText");
                var layout = Descendants(nested).OfType<OscilloscopeLayout>().Single();
                Check(layout.FitCell && nestedFace.ActualWidth > 0 && nestedFace.ActualHeight > 0, modelName + " fits grid cell");
                CheckPosition(nested, nestedTitle, nestedFace, "Above right", modelName + " grid title");
                CheckPosition(nested, nestedSubtitle, nestedFace, "Below left", modelName + " grid subtitle");
                var top = nestedTitle.TranslatePoint(new Point(), nested); var bottom = nestedSubtitle.TranslatePoint(new Point(), nested);
                Check(top.Y >= -0.1 && bottom.Y + nestedSubtitle.ActualHeight <= nested.ActualHeight + 0.1, modelName + " grid captions remain bounded");
            }
            finally { life.OnDocumentItemDetached(); gridWindow.Close(); grid.Children.Remove(model); }
        }
    }
}
