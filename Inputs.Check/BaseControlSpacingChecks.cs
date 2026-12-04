using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Controls.UI;
using PropertyManager;

internal static class BaseControlSpacingChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }

    public static void Run()
    {
        var variables = new VariableHandler();
        var model = new BaseControlViewModel(variables) { Width = 200, Height = 100 };
        foreach (var name in new[] { "Width", "Height" }) model.Bindings[name].PropertyName = "";
        model.OnDocumentItemReattached();
        Check(model.EffectiveMargin == new Thickness(0) && model.EffectivePadding == new Thickness(0), "margins and padding default to zero");

        var view = new BaseControlDocumentView { DataContext = model };
        var window = new Window { Content = view, Width = 500, Height = 400, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var control = (BaseControl)view.Content;
            var content = (FrameworkElement)control.Content;
            double baseline = content.TranslatePoint(new Point(0, 0), control).X;
            model.MarginLeft = 5; model.MarginTop = 6; model.MarginRight = 7; model.MarginBottom = 8;
            model.PaddingLeft = 9; model.PaddingTop = 10; model.PaddingRight = 11; model.PaddingBottom = 12;
            Pump();
            Check(control.Margin == new Thickness(5, 6, 7, 8) && control.Padding == new Thickness(9, 10, 11, 12), "direct margins and padding reach the control");
            Check(Math.Abs(content.TranslatePoint(new Point(0, 0), control).X - baseline - 9) < 1, "padding insets the content");

            variables.Set("ml", 20d); variables.Set("pt", 15);
            model.Bindings["MarginLeft"].PropertyName = "ml"; model.Bindings["PaddingTop"].PropertyName = "pt"; Pump();
            Check(control.Margin.Left == 20 && control.Padding.Top == 15 && control.Margin.Top == 6, "bound margin and padding apply");
            variables.Set("ml", 30d); Pump();
            Check(control.Margin.Left == 30, "live margin update");
            variables.Set("ml", -1d); Pump();
            Check(control.Margin.Left == 5 && model.Bindings["MarginLeft"].Status.Length > 0, "invalid margin falls back with status");
            Check(model.GetPropertyReferences().Any(r => r.PropertyName == "pt"), "padding reference reported");

            var saved = model.SaveDocumentData();
            var restored = new BaseControlViewModel(variables); restored.LoadDocumentData(saved);
            Check(restored.MarginBottom == 8 && restored.PaddingRight == 11 && restored.Bindings["MarginLeft"].PropertyName == "ml" && ((BaseControlViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "spacing persists and copies");
            var legacy = System.Text.Json.Nodes.JsonNode.Parse(saved.GetRawText())!.AsObject();
            foreach (var key in legacy.Select(p => p.Key).Where(k => k.StartsWith("Margin") || k.StartsWith("Padding")).ToList()) legacy.Remove(key);
            var old = new BaseControlViewModel(variables); old.LoadDocumentData(System.Text.Json.JsonDocument.Parse(legacy.ToJsonString()).RootElement);
            Check(old.MarginLeft == 0 && old.PaddingBottom == 0, "older documents default to zero");
            bool rejected = false; try { model.PaddingLeft = -1; } catch (ArgumentOutOfRangeException) { rejected = true; }
            Check(rejected, "negative spacing rejected");

            var details = new BaseControlDetails { DataContext = model };
            var host = new Window { Content = details, Width = 500, Height = 400, ShowInTaskbar = false };
            host.Show();
            try
            {
                Pump();
                foreach (var side in new[] { "Left", "Top", "Right", "Bottom" })
                    foreach (var kind in new[] { "Margin", "Padding" })
                        Check(details.FindName(kind + side + "Source") is PropertyValueSelector && details.FindName(kind + side + "Editor") is TextBox, $"{kind}{side} selector present");
            }
            finally { host.Close(); }
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }
}
