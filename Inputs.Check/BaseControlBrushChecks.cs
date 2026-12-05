using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using VariabeleManager;
using VariabeleManager.UI;

internal static class BaseControlBrushChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }

    public static void Run()
    {
        var variables = new VariableHandler();
        var model = new BaseControlViewModel(variables) { Title = "Title", SubTitle = "Subtitle", BackgroundColor = Colors.Beige };
        model.OnDocumentItemReattached();
        var names = new[] { "TitleColor", "SubTitleColor", "BackgroundColor", "DisabledBackgroundColor", "BorderColor", "SelectedBorderColor", "ErrorBorderColor" };
        foreach (var name in names)
        {
            var brush = new LinearGradientBrush(Colors.Red, Colors.Blue, 0); brush.Freeze();
            variables.Set("Brush_" + name, brush);
            model.Bindings[name].PropertyName = "Brush_" + name;
        }
        var documentView = new BaseControlDocumentView { DataContext = model };
        var details = new BaseControlDetails { DataContext = model };
        var panel = new StackPanel(); panel.Children.Add(documentView); panel.Children.Add(details);
        var window = new Window { Content = new ScrollViewer { Content = panel }, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var control = (BaseControl)documentView.Content;
            control.ApplyTemplate();
            var title = (TextBlock)control.Template.FindName("TitleText", control);
            var subtitle = (TextBlock)control.Template.FindName("SubTitleText", control);
            var border = (Border)control.Template.FindName("ControlBorder", control);
            foreach (var name in names)
            {
                var selector = (PropertyValueSelector)details.FindName(name + "Source");
                Check(selector.Kind == VariabeleValueKind.ColorOrBrush && selector.IsValid && model.Bindings[name].Status == "", name + " selector accepts brush");
                var choices = (ComboBox)selector.FindName("SourceSelector");
                Check(choices.Items.Cast<object>().Any(item => item.ToString()!.Contains("Brush_" + name)), name + " selector lists brush");
            }
            Check(ReferenceEquals(title.Foreground, variables.Get<Brush>("Brush_TitleColor")), "title uses gradient");
            Check(ReferenceEquals(subtitle.Foreground, variables.Get<Brush>("Brush_SubTitleColor")), "subtitle uses gradient");
            Check(ReferenceEquals(border.Background, variables.Get<Brush>("Brush_BackgroundColor")), "background uses gradient");
            Check(ReferenceEquals(border.BorderBrush, variables.Get<Brush>("Brush_BorderColor")), "border uses gradient");
            model.IsSelected = true; Pump();
            Check(ReferenceEquals(border.BorderBrush, variables.Get<Brush>("Brush_SelectedBorderColor")), "selected border uses gradient");
            model.HasError = true; Pump();
            Check(ReferenceEquals(border.BorderBrush, variables.Get<Brush>("Brush_ErrorBorderColor")), "error border has precedence");
            model.IsEnabled = false; Pump();
            Check(ReferenceEquals(border.Background, variables.Get<Brush>("Brush_DisabledBackgroundColor")), "disabled background uses gradient");
            model.IsEnabled = true; model.IsSelected = false; model.HasError = false; Pump();
            var replacement = new RadialGradientBrush(Colors.Green, Colors.Yellow); replacement.Freeze();
            int dirty = 0; model.DocumentDataChanged += (_, _) => dirty++;
            Task.Run(() => variables.Set("Brush_BackgroundColor", replacement)).GetAwaiter().GetResult(); Pump();
            Check(ReferenceEquals(border.Background, replacement) && dirty == 0, "worker update is rendered without dirtying document");
            variables.Set("Brush_BackgroundColor", System.Drawing.Color.Coral); Pump();
            Check(border.Background is SolidColorBrush solid && solid.Color == Colors.Coral && model.Bindings["BackgroundColor"].Status == "", "old color values still render");
            variables.Remove("Brush_BackgroundColor"); Pump();
            Check(border.Background is SolidColorBrush fallback && fallback.Color == Colors.Beige && model.Bindings["BackgroundColor"].Status.Length > 0, "missing brush falls back with status");
            variables.Set("Brush_BackgroundColor", replacement); Pump();
            var saved = model.SaveDocumentData();
            var copy = new BaseControlViewModel(variables); copy.LoadDocumentData(saved);
            Check(names.All(name => copy.Bindings[name].PropertyName == "Brush_" + name) && copy.BackgroundColor == Colors.Beige, "brush sources and color fallbacks persist");
            var snapshot = new VariableHandlerDocumentProperties(variables, new StructTypeRegistry(variables)).GetVariabeles();
            var restored = new VariableHandler();
            new VariableHandlerDocumentProperties(restored, new StructTypeRegistry(restored)).LoadVariabeles(snapshot);
            var reopened = new BaseControlViewModel(restored); reopened.LoadDocumentData(saved);
            Check(reopened.Bindings["BackgroundColor"].EffectiveBrush is RadialGradientBrush, "brush variables and bindings restore together");
            var derived = new ButtonsControl.ButtonsViewModel(variables);
            derived.OnDocumentItemReattached();
            derived.Bindings["BackgroundColor"].PropertyName = "Brush_BackgroundColor";
            var derivedView = new ButtonsControl.ButtonsDocumentView { DataContext = derived };
            panel.Children.Add(derivedView); Pump();
            var derivedControl = (BaseControl)derivedView.Content;
            derivedControl.ApplyTemplate();
            var derivedBorder = (Border)derivedControl.Template.FindName("ControlBorder", derivedControl);
            Check(ReferenceEquals(derivedBorder.Background, replacement), "derived document view renders brush");
            derived.OnDocumentItemDetached();
            foreach (var (modelName, viewName, borderName) in new[] { ("VUMeterViewModel", "VUMeterView", "MeterBorder"), ("OscilloscopeViewModel", "OscilloscopeView", "PlotBackground"), ("XYControlViewModel", "XYControlView", "PlotBackground") })
            {
                var assembly = typeof(VUMeter.UI.XYControlView).Assembly;
                var legacyModel = (BaseControlViewModel)Activator.CreateInstance(assembly.GetType("VUMeter.UI." + modelName, true)!, variables)!;
                legacyModel.OnDocumentItemReattached();
                foreach (var name in names) legacyModel.Bindings[name].PropertyName = "Brush_" + name;
                legacyModel.Title = "Title"; legacyModel.SubTitle = "Subtitle";
                var legacyView = (UserControl)Activator.CreateInstance(assembly.GetType("VUMeter.UI." + viewName, true)!)!;
                legacyView.DataContext = legacyModel;
                panel.Children.Add(legacyView); Pump();
                var legacyBorder = (Border)legacyView.FindName(borderName);
                var legacyBackground = viewName == "VUMeterView" ? (Panel)legacyView.FindName("MeterFace") : null;
                var legacyTitle = (TextBlock)legacyView.FindName(viewName == "XYControlView" ? "TitleText" : "ExternalTitleText");
                var legacySubtitle = (TextBlock)legacyView.FindName(viewName == "XYControlView" ? "SubtitleText" : "ExternalSubtitleText");
                Check(ReferenceEquals(legacyTitle.Foreground, variables.Get<Brush>("Brush_TitleColor")) && ReferenceEquals(legacySubtitle.Foreground, variables.Get<Brush>("Brush_SubTitleColor")), viewName + " caption brushes");
                Check(ReferenceEquals(legacyBackground is null ? legacyBorder.Background : legacyBackground.Background, replacement), viewName + " background brush");
                Check(ReferenceEquals(viewName == "VUMeterView" ? legacyBorder.Background : legacyBorder.BorderBrush, variables.Get<Brush>("Brush_BorderColor")), viewName + " normal border brush");
                legacyModel.IsEnabled = false; Pump();
                Check(ReferenceEquals(legacyBackground is null ? legacyBorder.Background : legacyBackground.Background, variables.Get<Brush>("Brush_DisabledBackgroundColor")), viewName + " disabled brush");
                legacyModel.IsEnabled = true;
                legacyModel.IsSelected = true; Pump();
                Check(ReferenceEquals(viewName == "VUMeterView" ? legacyBorder.Background : legacyBorder.BorderBrush, variables.Get<Brush>("Brush_SelectedBorderColor")), viewName + " selected brush");
                legacyModel.HasError = true; Pump();
                Check(ReferenceEquals(viewName == "VUMeterView" ? legacyBorder.Background : legacyBorder.BorderBrush, variables.Get<Brush>("Brush_ErrorBorderColor")), viewName + " error brush precedence");
                legacyModel.OnDocumentItemDetached();
                panel.Children.Remove(legacyView);
            }
            var foreign = Task.Run(() => new LinearGradientBrush(Colors.Black, Colors.White, 0)).GetAwaiter().GetResult();
            variables.Set("Brush_BackgroundColor", foreign); Pump();
            Check(model.Bindings["BackgroundColor"].Status.Length > 0 && border.Background is SolidColorBrush, "unusable cross-thread brush reports fallback");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }
}
