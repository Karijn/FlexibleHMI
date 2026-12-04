using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Containers.UI;
using Controls.Interfaces;
using Controls.UI;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using Microsoft.Extensions.DependencyInjection;
using OscilloscopeControl;
using PropertyManager;
using PropertyManager.Interfaces;

internal static class XYScopeChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        variables.Set("x", 4d); variables.Set("y", 6); variables.Set("offset", 2d);
        variables.Set("amplitude", 2d); variables.Set("label", "First"); variables.Set("color", System.Drawing.Color.Red);
        var resources = new ResourceDictionary();
        var services = new ServiceCollection();
        services.AddSingleton(resources); services.AddSingleton<IVariableHandler>(variables);
        services.AddSingleton<IApplicationLog, ApplicationLogService>();
        var registrator = new XYScopeRegistrator();
        registrator.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        registrator.InitializeAddIn(provider, new DataTemplateManager(resources));
        var option = provider.GetRequiredKeyedService<TreeItemOption>("xy-scope");
        var model = (XYScopeViewModel)option.Create();
        Check(model.Kind == "xy-scope" && !model.CanAcceptChildren &&
            model.Bindings[nameof(model.Width)].PropertyName == BaseControlDefaults.GetPropertyName(nameof(model.Width)) &&
            model.Bindings[nameof(model.Height)].PropertyName == BaseControlDefaults.GetPropertyName(nameof(model.Height)) &&
            Equals(model.Bindings[nameof(model.Width)].Effective, 200d) && Equals(model.Bindings[nameof(model.Height)].Effective, 100d),
            "tree option uses the standard global size bindings and defaults");
        variables.Set("Global_Width", 300d); variables.Set("Global_Height", 150d);
        Check(Equals(model.Bindings[nameof(model.Width)].Effective, 300d) && Equals(model.Bindings[nameof(model.Height)].Effective, 150d), "global size changes update XY scope dimensions");
        variables.Set("Global_Width", 200d); variables.Set("Global_Height", 100d);
        var templates = provider.GetServices<ViewTemplateRegistration>().Where(t => t.ViewModelType == typeof(XYScopeViewModel)).ToArray();
        Check(templates.Single(t => t.View == ViewKind.MainView).Template.LoadContent() is Border { Child: null }, "details panel has no XY scope preview");
        Check(templates.Single(t => t.View == ViewKind.DetailsView).Template.LoadContent() is XYScopeDetails, "details template");
        Check(((DataTemplate)resources[new DataTemplateKey(typeof(XYScopeViewModel))]).LoadContent() is XYScopeDocumentView, "document XY scope view remains registered");
        model.Bindings[nameof(model.Width)].PropertyName = "";
        model.Bindings[nameof(model.Height)].PropertyName = "";
        model.Width = 200; model.Height = 100;
        model.Width = 400; Check(model.Height == 100, "unbound dimensions remain independently editable");
        model.HorizontalLines = 4; model.VerticalLines = 8;
        var channel = model.AddChannel();
        channel.XProperty = "x"; channel.YProperty = "y"; channel.XOffsetProperty = "offset"; channel.YOffset = -2;
        channel.XAmplitudeProperty = "amplitude"; channel.YAmplitude = 2; channel.NameProperty = "label"; channel.ColorProperty = "color";
        channel.ShowTrail = true; channel.TrailSeconds = 1;
        model.AddChannel();
        model.OnDocumentItemReattached();
        try
        {
            Check(provider.GetRequiredService<IApplicationLog>().Entries.Any(entry => entry.Source == model.Name && entry.Message.Contains("sampling started", StringComparison.Ordinal)), "XY scope lifecycle is logged through dependency injection");
            Check(channel.Position == new Point(3, 2), "independent XY offsets and amplitudes");
            Check(channel.EffectiveName == "First" && channel.EffectiveColor == System.Windows.Media.Colors.Red, "bound name and color");
            variables.Set("x", 8d);
            Check(channel.Position == new Point(5, 2), "live input updates position");
            variables.Set("amplitude", 0d);
            Check(channel.Position is null && channel.Status.Contains("X amplitude"), "invalid binding is visible and suppresses point");
            variables.Set("amplitude", 2d);
            Check(channel.Position == new Point(5, 2) && channel.Status.Length == 0, "binding recovers");
            Check(model.GetPropertyReferences().Count(r => r.Location.StartsWith("Channel 1")) == 6, "all configured channel bindings are reported");
            var update = typeof(XYScopeChannel).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var trailProperty = typeof(XYScopeChannel).GetProperty("Trail", BindingFlags.NonPublic | BindingFlags.Instance)!;
            int TrailCount() => (int)trailProperty.GetValue(channel)!.GetType().GetProperty("Count")!.GetValue(trailProperty.GetValue(channel))!;
            update.Invoke(channel, [0d, true]); update.Invoke(channel, [0.5d, true]);
            Check(TrailCount() == 2, "trail samples recorded");
            update.Invoke(channel, [1.01d, false]);
            Check(TrailCount() == 1, "trail expires according to configured duration");
            channel.ShowTrail = false;
            Check(TrailCount() == 0, "disabling trail clears samples");
            variables.Set("grid", 3); variables.Set("trail", true); variables.Set("duration", 1.5d);
            model.HorizontalLinesProperty = "grid"; channel.ShowTrailProperty = "trail"; channel.TrailSecondsProperty = "duration";
            Check(model.EffectiveHorizontalLines == 3 && channel.EffectiveShowTrail && channel.EffectiveTrailSeconds == 1.5, "grid and trail property values are applied");
            variables.Set("grid", 101);
            Check(model.EffectiveHorizontalLines == 4 && model.GridStatus.Length > 0, "invalid bound grid falls back and reports status");
            variables.Set("grid", 5);
            Check(model.EffectiveHorizontalLines == 5 && model.GridStatus.Length == 0, "grid source recovers");
            variables.Set("duration", 0d);
            Check(!channel.EffectiveShowTrail && channel.Status.Contains("Trail duration"), "invalid trail duration disables the trail");
            variables.Set("duration", 2d);
            Check(channel.EffectiveShowTrail && channel.EffectiveTrailSeconds == 2 && channel.Status.Length == 0, "trail duration recovers");
            channel.XAmplitudeEditor.Text = "-1";
            Check(channel.XAmplitude == 1 && channel.XAmplitudeEditor.Status.Length == 0, "inactive invalid direct value is hidden");
            channel.XAmplitudeProperty = "";
            Check(channel.XAmplitudeEditor.Status.Length > 0, "invalid direct value is shown when selected");
            channel.XAmplitudeProperty = "amplitude";
            Check(channel.XAmplitudeEditor.Status.Length == 0, "switching sources hides inactive validation");
            Check(model.GetPropertyReferences().Any(r => r.PropertyName == "grid") && model.GetPropertyReferences().Any(r => r.PropertyName == "duration"), "grid and trail sources appear in property usages");
            var saved = model.SaveDocumentData();
            var copy = (XYScopeViewModel)model.Copy();
            Check(copy.SaveDocumentData().GetRawText() == saved.GetRawText() && copy.Channels.Count == 2, "copy preserves all settings");
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject();
            legacy.Remove("HorizontalLinesProperty"); legacy.Remove("VerticalLinesProperty");
            legacy["Channels"]![0]!.AsObject().Remove("ShowTrailProperty"); legacy["Channels"]![0]!.AsObject().Remove("TrailSecondsProperty");
            var restored = new XYScopeViewModel(variables);
            restored.LoadDocumentData(JsonSerializer.SerializeToElement(legacy));
            Check(restored.HorizontalLinesProperty == "" && restored.Channels[0].ShowTrailProperty == "" && restored.Channels[0].TrailSecondsProperty == "", "old documents load with direct grid and trail settings");
            using var invalid = JsonDocument.Parse("{\"Base\":{},\"HorizontalLines\":101,\"VerticalLines\":2,\"Channels\":[]}");
            try { model.LoadDocumentData(invalid.RootElement); throw new Exception("invalid settings accepted"); }
            catch (InvalidDataException) { }
            Check(model.SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid settings do not mutate the control");
            CheckRendering(variables, update);
            CheckEditor(variables);
            CheckCaptions(variables);
            CheckCaptionsInGrid(variables);
        }
        finally { model.OnDocumentItemDetached(); }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static void CheckCaptions(IVariableHandler variables)
    {
        var model = new XYScopeViewModel(variables) { Title = "Title", SubTitle = "Subtitle", Width = 320, Height = 180 };
        model.Bindings[nameof(model.Width)].PropertyName = "";
        model.Bindings[nameof(model.Height)].PropertyName = "";
        model.Bindings[nameof(model.TitlePlacement)].PropertyName = "";
        model.Bindings[nameof(model.SubTitlePlacement)].PropertyName = "";
        model.OnDocumentItemReattached();
        var view = new XYScopeDocumentView { DataContext = model };
        var window = new Window { Content = view, Width = 500, Height = 400, ShowInTaskbar = false };
        window.Show();
        try
        {
            void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
            Pump();
            var scope = Descendants(view).OfType<XYScope>().Single();
            var title = (TextBlock)scope.Template.FindName("TitleText", scope);
            var subtitle = (TextBlock)scope.Template.FindName("SubTitleText", scope);
            var border = (Border)scope.Template.FindName("ControlBorder", scope);
            Rect Bounds(FrameworkElement element) => element.TransformToAncestor(scope).TransformBounds(new Rect(new Point(), element.RenderSize));
            foreach (var placement in Enum.GetValues<CaptionPlacement>())
            {
                model.TitlePlacement = placement; model.SubTitlePlacement = placement; Pump();
                var t = Bounds(title); var s = Bounds(subtitle); var b = Bounds(border);
                var below = placement >= CaptionPlacement.BelowLeft;
                var alignment = placement switch { CaptionPlacement.AboveCenter or CaptionPlacement.BelowCenter => HorizontalAlignment.Center, CaptionPlacement.AboveRight or CaptionPlacement.BelowRight => HorizontalAlignment.Right, _ => HorizontalAlignment.Left };
                Check(title.HorizontalAlignment == alignment && subtitle.HorizontalAlignment == alignment, $"{placement} alignment");
                double AlignedDistance(Rect r) => alignment switch { HorizontalAlignment.Left => Math.Abs(r.Left - b.Left), HorizontalAlignment.Right => Math.Abs(r.Right - b.Right), _ => Math.Abs((r.Left + r.Right - b.Left - b.Right) / 2) };
                Check(AlignedDistance(t) < 1 && AlignedDistance(s) < 1, $"{placement} horizontal position");
                Check(below ? t.Top >= b.Bottom && s.Top >= t.Bottom : t.Bottom <= s.Top && s.Bottom <= b.Top, $"{placement} vertical placement");
                Check(t.Bottom <= scope.ActualHeight + 0.01 && s.Bottom <= scope.ActualHeight + 0.01 && b.Bottom <= scope.ActualHeight + 0.01, $"{placement} captions and plot remain inside scope");
                var plot = (FrameworkElement)scope.Content;
                var p = Bounds(plot);
                Check(p.Top >= b.Top && p.Bottom <= b.Bottom + 0.01 && p.Right <= b.Right + 0.01, $"{placement} plot stays inside border");
            }
            model.TitlePlacement = CaptionPlacement.BelowRight; model.SubTitlePlacement = CaptionPlacement.AboveCenter; Pump();
            Check(Bounds(subtitle).Bottom <= Bounds(border).Top && Bounds(title).Top >= Bounds(border).Bottom, "title and subtitle can be placed independently");
            variables.Set("xyTitlePlacement", "AboveRight"); variables.Set("xySubtitlePlacement", "BelowLeft");
            model.Bindings[nameof(model.TitlePlacement)].PropertyName = "xyTitlePlacement";
            model.Bindings[nameof(model.SubTitlePlacement)].PropertyName = "xySubtitlePlacement"; Pump();
            Check(title.HorizontalAlignment == HorizontalAlignment.Right && subtitle.HorizontalAlignment == HorizontalAlignment.Left && Bounds(title).Bottom <= Bounds(border).Top && Bounds(subtitle).Top >= Bounds(border).Bottom, "property-backed placements position each caption independently");
            variables.Set("xyTitlePlacement", "BelowCenter"); variables.Set("xySubtitlePlacement", "AboveRight"); Pump();
            Check(title.HorizontalAlignment == HorizontalAlignment.Center && subtitle.HorizontalAlignment == HorizontalAlignment.Right && Bounds(title).Top >= Bounds(border).Bottom && Bounds(subtitle).Bottom <= Bounds(border).Top, "property changes update caption placements live");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }

    private static void CheckCaptionsInGrid(IVariableHandler variables)
    {
        var services = new ServiceCollection();
        services.AddSingleton(variables);
        new Containers.UI.AddinRegistrator().RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        var gridModel = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
        var model = new XYScopeViewModel(variables) { Title = "Title", SubTitle = "Subtitle" };
        model.Bindings[nameof(model.TitlePlacement)].PropertyName = "";
        model.Bindings[nameof(model.SubTitlePlacement)].PropertyName = "";
        gridModel.Children.Add(model);
        model.OnDocumentItemReattached();
        var view = new GridContainerView { DataContext = gridModel, Width = 600, Height = 600 };
        var window = new Window { Content = view, Width = 700, Height = 700, ShowInTaskbar = false };
        window.Show();
        try
        {
            void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
            Pump();
            var scope = Descendants(view).OfType<XYScope>().Single();
            var title = (TextBlock)scope.Template.FindName("TitleText", scope);
            var subtitle = (TextBlock)scope.Template.FindName("SubTitleText", scope);
            var border = (Border)scope.Template.FindName("ControlBorder", scope);
            Rect Bounds(FrameworkElement element) => element.TransformToAncestor(scope).TransformBounds(new Rect(new Point(), element.RenderSize));
            foreach (var placement in Enum.GetValues<CaptionPlacement>())
            {
                model.TitlePlacement = placement; model.SubTitlePlacement = placement; Pump();
                var t = Bounds(title); var s = Bounds(subtitle); var b = Bounds(border);
                bool below = placement >= CaptionPlacement.BelowLeft;
                Check(below ? t.Top >= b.Bottom && s.Top >= t.Bottom : t.Bottom <= s.Top && s.Bottom <= b.Top, $"{placement} captions in grid");
                Check(t.Bottom <= scope.ActualHeight + .01 && s.Bottom <= scope.ActualHeight + .01, $"{placement} captions in scope bounds in grid");
                var cell = (FrameworkElement)Descendants(view).OfType<GridContainerPanel>().Single().Children[0];
                var captionInCell = subtitle.TransformToAncestor(cell).TransformBounds(new Rect(new Point(), subtitle.RenderSize));
                Check(captionInCell.Bottom <= cell.ActualHeight + .01, $"{placement} subtitle visible within cell: {captionInCell.Bottom} > {cell.ActualHeight}");
            }
            model.TitlePlacement = CaptionPlacement.BelowRight; model.SubTitlePlacement = CaptionPlacement.AboveCenter; Pump();
            Check(Bounds(subtitle).Bottom <= Bounds(border).Top && Bounds(title).Top >= Bounds(border).Bottom, "independent placements in grid");
            variables.Set("gridTitlePlacement", "AboveRight"); variables.Set("gridSubtitlePlacement", "BelowLeft");
            model.Bindings[nameof(model.TitlePlacement)].PropertyName = "gridTitlePlacement";
            model.Bindings[nameof(model.SubTitlePlacement)].PropertyName = "gridSubtitlePlacement"; Pump();
            Check(title.HorizontalAlignment == HorizontalAlignment.Right && subtitle.HorizontalAlignment == HorizontalAlignment.Left && Bounds(title).Bottom <= Bounds(border).Top && Bounds(subtitle).Top >= Bounds(border).Bottom, "property-backed placements in grid");
            variables.Set("gridTitlePlacement", "BelowCenter"); variables.Set("gridSubtitlePlacement", "AboveRight"); Pump();
            Check(title.HorizontalAlignment == HorizontalAlignment.Center && subtitle.HorizontalAlignment == HorizontalAlignment.Right && Bounds(title).Top >= Bounds(border).Bottom && Bounds(subtitle).Bottom <= Bounds(border).Top, "live property-backed placements in grid");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }

    private static void CheckEditor(IVariableHandler variables)
    {
        var model = new XYScopeViewModel(variables);
        model.AddChannel();
        var details = new XYScopeDetails { DataContext = model };
        var window = new Window { Content = details, Width = 600, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            var controls = Descendants(details).ToArray();
            var channel = model.Channels[0];
            var selectors = controls.OfType<PropertyValueSelector>().Where(s => ReferenceEquals(s.DataContext, channel)).ToArray();
            Check(selectors.Length == 10 && selectors.All(s => ReferenceEquals(s.Variables, variables)), "all channel properties use connected selectors");
            var xSelector = selectors.Single(s => s.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)?.ParentBinding.Path.Path == "XProperty");
            xSelector.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "x");
            Check(channel.XProperty == "x" && xSelector.IsValid, "channel selector accepts a numeric property");
            xSelector.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "");
            xSelector.SetCurrentValue(PropertyValueSelector.LiteralValueProperty, "3.5");
            Check(channel.X == 3.5, "channel selector edits a direct value");
            var showTrail = selectors.Single(s => s.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)?.ParentBinding.Path.Path == "ShowTrailProperty");
            showTrail.SetCurrentValue(PropertyValueSelector.LiteralValueProperty, "True");
            Check(channel.ShowTrail && channel.EffectiveShowTrail, "Boolean selector enables a direct trail");
            showTrail.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "trail");
            Check(channel.ShowTrailProperty == "trail" && channel.EffectiveShowTrail, "Boolean selector binds the trail source");
            var grid = (PropertyValueSelector)details.FindName("HorizontalLinesSelector");
            grid.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, "grid");
            Check(model.HorizontalLinesProperty == "grid" && model.EffectiveHorizontalLines == 5, "grid selector binds its source");
            var remove = controls.OfType<Button>().First(b => Equals(b.Content, "Remove channel"));
            Check(remove.Command is not null && remove.CommandParameter == model.Channels[0], "remove button is bound to the channel");
            remove.Command!.Execute(remove.CommandParameter);
            Check(model.Channels.Count == 0, "remove button removes its channel");
        }
        finally { window.Close(); }
    }

    private static void CheckRendering(IVariableHandler variables, MethodInfo update)
    {
        var model = new XYScopeViewModel(variables) { HorizontalLines = 1, VerticalLines = 1 };
        var channel = model.AddChannel();
        channel.Name = ""; channel.X = -0.5; channel.Y = 0.5; channel.ShowTrail = true; channel.TrailSeconds = 1;
        double now = model.Time;
        update.Invoke(channel, [now - 0.8, true]);
        channel.X = 0.5;
        update.Invoke(channel, [now - 0.5, true]);
        var scope = new XYScope { Model = model };
        var plot = (FrameworkElement)scope.Content;
        plot.Measure(new Size(200, 200)); plot.Arrange(new Rect(0, 0, 200, 200)); plot.UpdateLayout();
        var bitmap = new RenderTargetBitmap(200, 200, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(plot);
        var pixels = new byte[200 * 200 * 4]; bitmap.CopyPixels(pixels, 800, 0);
        byte Green(int x, int y) => pixels[(y * 200 + x) * 4 + 1];
        Check(Green(100, 25) > 20, "vertical grid line is rendered");
        Check(Green(25, 100) > 20, "horizontal grid line is rendered");
        Check(Green(75, 50) > 20 && Green(75, 50) < 220, "trail segment is drawn with partial opacity");
        Check(Green(150, 50) > 220, "current point is drawn at the scaled XY position");
    }
}
