using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Containers.UI;
using Controls.UI;
using FlexibleHMI.Interfaces;
using LedBarControl;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;
using PropertyManager.Interfaces;

internal static class LedBarControlChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static bool SegmentColor(GeometryDrawing drawing, Color color) => drawing.Brush is LinearGradientBrush brush && brush.GradientStops.Count == 3 && brush.GradientStops[1].Color == color;
    private static IEnumerable<GeometryDrawing> Geometry(Drawing drawing)
    {
        if (drawing is GeometryDrawing geometry) yield return geometry;
        if (drawing is DrawingGroup group) foreach (var child in group.Children) foreach (var geometryChild in Geometry(child)) yield return geometryChild;
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i); yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        var services = new ServiceCollection();
        services.AddSingleton<IVariableHandler>(variables); services.AddSingleton(resources);
        var registrator = new LedBarRegistrator(); registrator.RegisterAddIn(services);
        var containerRegistrator = new Containers.UI.AddinRegistrator(); containerRegistrator.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        var templates = new DataTemplateManager(resources);
        registrator.InitializeAddIn(provider, templates); containerRegistrator.InitializeAddIn(provider, templates);
        var option = provider.GetRequiredKeyedService<TreeItemOption>("led-bar-control");
        var model = (LedBarViewModel)option.Create();
        Check(model.Kind == "led-bar-control" && !model.CanAcceptChildren && model.Width == 240 && model.Height == 240 && model.Channels.Count == 1, "tree registration and defaults");
        Check(((DataTemplate)resources[new DataTemplateKey(typeof(LedBarViewModel))]).LoadContent() is LedBarDocumentView, "document template registered");
        var registrations = provider.GetServices<ViewTemplateRegistration>().Where(t => t.ViewModelType == typeof(LedBarViewModel)).ToArray();
        Check(registrations.Single(t => t.View == ViewKind.MainView).Template.LoadContent() is Border { Child: null } && registrations.Single(t => t.View == ViewKind.DetailsView).Template.LoadContent() is LedBarDetails, "details without preview");
        model.Width = 320; Check(model.Height == 240, "independent dimensions");
        var a = model.Channels[0]; var b = model.AddChannel();
        model.Segments.Text = "10"; model.LitRows.Text = "0";
        a.Signal.Text = 0.5.ToString(CultureInfo.CurrentCulture); b.Signal.Text = "1"; b.Color.Text = "Red";
        Check(a.Level == .5 && b.Level == 1, "independent direct levels");
        variables.Set("level", 8d); variables.Set("offset", 2); variables.Set("amplitude", 20d);
        variables.Set("segments", 10); variables.Set("rows", 2); variables.Set("fall", false); variables.Set("speed", 2d);
        variables.Set("name", "Left"); variables.Set("color", System.Drawing.Color.Blue);
        a.Signal.PropertyName = "level"; a.Offset.PropertyName = "offset"; a.Amplitude.PropertyName = "amplitude";
        a.Name.PropertyName = "name"; a.Color.PropertyName = "color";
        model.Segments.PropertyName = "segments"; model.LitRows.PropertyName = "rows"; model.FallDown.PropertyName = "fall"; model.FallSpeed.PropertyName = "speed";
        model.OnDocumentItemReattached();
        var view = new LedBarDocumentView { DataContext = model };
        var details = new LedBarDetails { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            Check(a.Level == .5 && a.Name.Effective == "Left" && a.Color.Effective == "#FF0000FF" && model.EffectiveSegments == 10 && model.EffectiveLitRows == 2, "property-backed settings resolve");
            Check(model.GetPropertyReferences().Count(r => new[] { "level", "offset", "amplitude", "segments", "rows", "fall", "speed", "name", "color" }.Contains(r.PropertyName)) == 9, "all bindings reported");
            Check(Descendants(details).OfType<PropertyValueSelector>().Count() >= 14, "settings expose selectors");
            var bar = Descendants(view).OfType<LedBar>().Single();
            var drawing = VisualTreeHelper.GetDrawing((Visual)bar.Content);
            var rectangles = Geometry(drawing).Where(d => d.Geometry is RectangleGeometry).ToList();
            Check(rectangles.Count == 21, $"ten segments per independent channel plus background, got {rectangles.Count}");
            Check(rectangles.Count(d => SegmentColor(d, Colors.Blue)) == 2, "selected rows illuminated in channel color");
            Check(rectangles.Count(d => SegmentColor(d, Colors.Red)) == 2, "second channel renders independently");
            Check(rectangles.Count(d => SegmentColor(d, Color.FromRgb(0, 0, 51))) == 8 && rectangles.Count(d => SegmentColor(d, Color.FromRgb(51, 0, 0))) == 8, "unlit segments retain dimmed colors");
            var lit = rectangles.First(d => SegmentColor(d, Colors.Blue));
            var gradient = (LinearGradientBrush)lit.Brush;
            Check(gradient.IsFrozen && gradient.GradientStops[0].Color.R > 0 && gradient.GradientStops[2].Color.B < 255 && lit.Geometry is RectangleGeometry { RadiusX: > 0, RadiusY: > 0 }, "segments have frozen shaded brushes and rounded corners");
            variables.Set("rows", 0); variables.Set("level", 18d); Pump();
            Check(a.Level == 1 && model.EffectiveLitRows == 0, "live property changes update level");
            rectangles = Geometry(VisualTreeHelper.GetDrawing((Visual)bar.Content)).Where(d => d.Geometry is RectangleGeometry).ToList();
            Check(rectangles.Count(d => SegmentColor(d, Colors.Blue)) == 10 && rectangles.Count(d => SegmentColor(d, Colors.Red)) == 10, "zero lit rows displays full bars");
            variables.Set("color", System.Drawing.Color.FromArgb(128, 40, 100, 200)); Pump();
            rectangles = Geometry(VisualTreeHelper.GetDrawing((Visual)bar.Content)).Where(d => d.Geometry is RectangleGeometry).ToList();
            var translucent = rectangles.Where(d => SegmentColor(d, Color.FromArgb(128, 40, 100, 200))).ToArray();
            Check(translucent.Length == 10 && translucent.All(d => ((LinearGradientBrush)d.Brush).GradientStops.All(stop => stop.Color.A == 128)), "live color and alpha apply to every lit segment");
            variables.Set("color", System.Drawing.Color.Blue); Pump();
            variables.Set("amplitude", 0d); Pump();
            Check(a.Amplitude.Status.Length > 0 && a.Level == 1, "invalid bound amplitude is reported and uses direct fallback");
            variables.Set("amplitude", 20d); Pump(); Check(a.Amplitude.Status.Length == 0, "bound setting recovers");
            var selector = (PropertyValueSelector)details.FindName("SegmentsSelector");
            selector.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "");
            selector.SetCurrentValue(PropertyValueSelector.LiteralValueProperty, "12"); Pump();
            Check(model.Segments.PropertyName == "" && model.EffectiveSegments == 12, "selector updates the model and display settings");
            selector.SetCurrentValue(PropertyValueSelector.LiteralValueProperty, "0"); Pump();
            Check(model.Segments.Status.Length > 0 && model.EffectiveSegments == 12, "invalid direct segment count is retained as an error");
            selector.SetCurrentValue(PropertyValueSelector.LiteralValueProperty, "10"); Pump();
            Check(model.Segments.Status.Length == 0 && model.EffectiveSegments == 10, "direct correction clears error");
            var culture = CultureInfo.CurrentCulture;
            try { CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL"); b.Signal.Text = "0,25"; Check(b.Level == .25, "localized numeric input"); }
            finally { CultureInfo.CurrentCulture = culture; }
            var saved = model.SaveDocumentData();
            var copy = (LedBarViewModel)model.Copy();
            Check(copy.SaveDocumentData().GetRawText() == saved.GetRawText() && copy.Channels.Count == 2, "copy preserves settings and channels");
            var restored = new LedBarViewModel(variables); restored.LoadDocumentData(saved);
            Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText() && restored.Channels[0].Signal.PropertyName == "level", "saved settings and sources round trip");
            var bad = JsonNode.Parse(saved.GetRawText())!.AsObject(); bad["Segments"]!["Text"] = "-1";
            try { model.LoadDocumentData(JsonSerializer.SerializeToElement(bad)); throw new Exception("invalid settings accepted"); }
            catch (InvalidDataException) { }
            Check(model.SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid settings do not mutate the control");
            var update = typeof(LedBarChannel).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance)!;
            b.Signal.Text = "1";
            b.Signal.Text = "0";
            update.Invoke(b, [10, false, 2d, 0d]);
            b.Signal.Text = "1";
            update.Invoke(b, [10, true, 2d, 0d]);
            model.FallDown.PropertyName = ""; model.FallDown.Text = "True"; b.Signal.Text = "0";
            update.Invoke(b, [10, true, 2d, 1d]);
            Check(Math.Abs(b.Level - .8) < .02, "fall speed is measured in segments per second");
            update.Invoke(b, [10, false, 2d, 0d]); Check(b.Level == 0, "disabled fall is immediate");
            b.Signal.Text = "1"; update.Invoke(b, [10, true, 2d, 0d]); Check(b.Level == 1, "rising level is immediate");
            model.OnDocumentItemDetached();
            Check(a.Level == 0 && b.Level == 0, "detaching clears animated levels");
            variables.Set("level", 0d); model.OnDocumentItemReattached();
            Check(a.Level == .1 && b.Level == 1, "reattaching refreshes current inputs");
            var grid = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
            grid.Children.Add(model);
            var gridView = new GridContainerView { DataContext = grid, Width = 700, Height = 600 };
            var gridWindow = new Window { Content = gridView, Width = 800, Height = 700, ShowInTaskbar = false };
            gridWindow.Show();
            try
            {
                Pump();
                var hosted = Descendants(gridView).OfType<LedBar>().Single();
                Check(ReferenceEquals(hosted.Model, model) && hosted.ActualWidth == 320 && hosted.ActualHeight == 240, "document grid hosts the registered meter with its configured dimensions");
            }
            finally { gridWindow.Close(); grid.Children.Remove(model); }
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }
}
