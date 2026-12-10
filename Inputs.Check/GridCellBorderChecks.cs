using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Controls.UI;
using GridControl;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class GridCellBorderChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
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

    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("show", false);
        variables.Set("device", new StructValue("Device", new Dictionary<string, object?> { ["borders"] = false }));
        var model = new GridControlViewModel(variables);
        model.Cells[0].BorderWidth = 3;
        model.Cells[0].BorderColor = Colors.Red;
        model.Cells[1].BorderWidth = 5;
        model.OnDocumentItemReattached();
        var view = new GridDocumentView { DataContext = model };
        var window = new Window { Content = view, Width = 600, Height = 600, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            Border CellBorder(GridCellDefinition cell) => Descendants(view).OfType<Border>().Single(border => ReferenceEquals(border.DataContext, cell) && border.Child is ItemsControl);
            var first = CellBorder(model.Cells[0]);
            var second = CellBorder(model.Cells[1]);
            var panel = Descendants(view).OfType<CellGridPanel>().Single();
            Check(model.ShowCellBorders && model.EffectiveShowCellBorders && first.BorderThickness == new Thickness(3) && second.BorderThickness == new Thickness(5), "configured borders are visible by default");
            Check(!panel.ShowGridLines, "grid guides remain separate");
            var field = (GridBoolField)model.GridFields.Single(item => item.Label == "Show cell borders");
            field.Value = false; Pump();
            Check(!model.EffectiveShowCellBorders && first.BorderThickness == new Thickness(0) && second.BorderThickness == new Thickness(0), "direct setting hides all cell borders");
            Check(model.Cells[0].BorderWidth == 3 && model.Cells[0].BorderColor == Colors.Red && !panel.ShowGridLines, "hiding retains styling and leaves grid guides unchanged");
            model.Cells[0].BorderWidth = 6;
            field.Value = true; Pump();
            Check(first.BorderThickness == new Thickness(6) && second.BorderThickness == new Thickness(5), "showing restores current individual widths");
            model.ShowGrid = true; model.ShowCellBorders = false; Pump();
            Check(panel.ShowGridLines && first.BorderThickness == new Thickness(0), "grid guides and cell borders are independent");
            model.Bindings["ShowCellBorders"].PropertyName = "show"; Pump();
            int changes = 0;
            model.DocumentDataChanged += (_, _) => changes++;
            variables.Set("show", true); Pump();
            Check(first.BorderThickness == new Thickness(6) && model.EffectiveShowCellBorders && changes == 0, "Boolean changes show borders without marking settings dirty");
            variables.Set("show", false); Pump();
            Check(first.BorderThickness == new Thickness(0) && !model.EffectiveShowCellBorders, "Boolean changes hide borders");
            Task.Run(() => variables.Set("show", true)).GetAwaiter().GetResult(); Pump();
            Check(first.BorderThickness == new Thickness(6) && changes == 0, "background variable changes update the view without dirtying settings");
            variables.Remove("show"); Pump();
            Check(!model.EffectiveShowCellBorders && model.Bindings["ShowCellBorders"].Status.Length > 0, "missing binding reports error and uses direct setting");
            variables.Set("show", "invalid"); Pump();
            Check(!model.EffectiveShowCellBorders && model.Bindings["ShowCellBorders"].Status.Length > 0, "wrong type is reported");
            model.Bindings["ShowCellBorders"].PropertyName = "device.borders"; Pump();
            Check(model.GetPropertyReferences().Any(reference => reference.PropertyName == "device.borders"), "source appears in property references");
            Check(VariabeleBinding.TrySet(variables, "device.borders", true), "struct field update succeeds"); Pump();
            Check(model.EffectiveShowCellBorders && first.BorderThickness == new Thickness(6), "bound struct field updates border visibility");
            var saved = model.SaveDocumentData();
            var copy = (GridControlViewModel)model.Copy();
            Check(!copy.ShowCellBorders && copy.Bindings["ShowCellBorders"].PropertyName == "device.borders" && copy.Cells[0].BorderWidth == 6, "copy retains direct setting, source and per-cell styling");
            var restored = new GridControlViewModel(variables); restored.LoadDocumentData(saved);
            Check(!restored.ShowCellBorders && restored.EffectiveShowCellBorders && restored.Bindings["ShowCellBorders"].PropertyName == "device.borders", "saved settings restore binding and fallback");
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject();
            legacy.Remove("ShowCellBorders");
            legacy["Base"]!["PropertySources"]!.AsObject().Remove("ShowCellBorders");
            restored.LoadDocumentData(JsonSerializer.SerializeToElement(legacy));
            Check(restored.ShowCellBorders && restored.EffectiveShowCellBorders, "legacy documents preserve visible borders");
            var details = new GridDetails { DataContext = model };
            window.Content = details; Pump();
            var selector = Descendants(details).OfType<PropertyValueSelector>().Single(item => item.DataContext == field);
            Check(selector.Kind == VariabeleValueKind.Boolean && ReferenceEquals(selector.Variables, variables) && selector.PropertyName == "device.borders", "details exposes the typed binding selector");
            selector.SetCurrentValue(PropertyValueSelector.PropertyNameProperty, ""); Pump();
            Check(model.Bindings["ShowCellBorders"].PropertyName == "" && !model.EffectiveShowCellBorders, "switching to direct restores the configured value");
            var checkbox = Descendants(details).OfType<CheckBox>().Single(item => ReferenceEquals(item.DataContext, field) && item.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "Value");
            Check(checkbox.IsVisible && checkbox.IsChecked == false, "direct checkbox displays the configured value");
            checkbox.SetCurrentValue(CheckBox.IsCheckedProperty, true); Pump();
            Check(model.ShowCellBorders && model.EffectiveShowCellBorders, "direct checkbox updates the setting");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
        CheckSpans();
    }

    private static void CheckSpans()
    {
        var variables = new VariableHandler();
        variables.Set("span", 2);
        var model = new GridControlViewModel(variables);
        foreach (var cell in model.Cells) { cell.BorderColor = Colors.Blue; cell.BorderWidth = 4; }
        var spanning = model.Cells[0];
        spanning.BorderColor = Colors.Red;
        spanning.HorizontalAlignment = HorizontalAlignment.Left;
        spanning.VerticalAlignment = VerticalAlignment.Top;
        spanning.Margin = 10;
        spanning.ColumnSpan = 2;
        model.OnDocumentItemReattached();
        var view = new GridDocumentView { DataContext = model };
        var window = new Window { Content = view, Width = 500, Height = 500, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var panel = Descendants(view).OfType<CellGridPanel>().Single();
            var overlay = Descendants(view).OfType<CellBordersOverlay>().Single();
            byte[] Snapshot()
            {
                Pump();
                int width = (int)Math.Ceiling(overlay.ActualWidth), height = (int)Math.Ceiling(overlay.ActualHeight);
                var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(overlay);
                var pixels = new byte[width * height * 4]; bitmap.CopyPixels(pixels, width * 4, 0);
                return pixels;
            }
            byte Alpha(byte[] pixels, double x, double y)
            {
                var point = panel.TranslatePoint(new Point(x, y), overlay);
                return pixels[((int)point.Y * (int)Math.Ceiling(overlay.ActualWidth) + (int)point.X) * 4 + 3];
            }
            byte Red(byte[] pixels, double x, double y)
            {
                var point = panel.TranslatePoint(new Point(x, y), overlay);
                return pixels[((int)point.Y * (int)Math.Ceiling(overlay.ActualWidth) + (int)point.X) * 4 + 2];
            }
            double width = panel.ActualWidth, height = panel.ActualHeight;
            var pixels = Snapshot();
            Check(Red(pixels, width * 0.75, 2) > 200 && Red(pixels, 2, height * 0.25) > 200 && Red(pixels, width - 2, height * 0.25) > 200, "column span border outlines the full area despite content alignment and margin");
            Check(Alpha(pixels, width / 2, height * 0.25) == 0, "covered cell border is absent inside column span");
            Check(Alpha(pixels, width / 2, height * 0.75) > 200, "uncovered cells retain their borders");
            spanning.ColumnSpan = 1; spanning.RowSpan = 2;
            pixels = Snapshot();
            Check(Red(pixels, 2, height * 0.75) > 200 && Red(pixels, width * 0.25, height - 2) > 200, "row span border outlines the full height");
            Check(Alpha(pixels, width * 0.25, height / 2) == 0, "covered cell border is absent inside row span");
            var spanField = (GridTextField)spanning.Fields.Single(field => field.Label == "Column span");
            spanField.Binding.PropertyName = "span";
            pixels = Snapshot();
            Check(Red(pixels, width - 2, height * 0.75) > 200 && Alpha(pixels, width / 2, height / 2) == 0, "bound column span updates the full two-dimensional outline");
            variables.Set("span", 1); pixels = Snapshot();
            Check(Alpha(pixels, width / 2, height * 0.75) > 200, "reducing a bound span restores uncovered borders");
            model.ShowCellBorders = false; pixels = Snapshot();
            Check(Alpha(pixels, 2, height * 0.75) == 0, "visibility switch hides spanning borders");
            model.ShowCellBorders = true; pixels = Snapshot();
            Check(Red(pixels, 2, height * 0.75) > 200, "visibility switch restores spanning borders");
            model.EqualColumnWidths = false; model.EqualRowHeights = false;
            model.ColumnTracks[0].Size = "80"; model.ColumnTracks[1].Size = "160";
            model.RowTracks[0].Size = "60"; model.RowTracks[1].Size = "180";
            variables.Set("span", 2); pixels = Snapshot();
            Check(Red(pixels, width - 2, 120) > 200 && Alpha(pixels, 80, 120) == 0 && Alpha(pixels, 40, 60) == 0, "spanning outlines follow unequal track sizes");
            spanning.RowSpan = 1; pixels = Snapshot();
            Check(Red(pixels, width - 2, 30) > 200 && Alpha(pixels, 80, 120) > 200, "track resizing and span changes restore uncovered cell borders");
            Check(model.Cells.Count == 4 && Descendants(view).OfType<ContentPresenter>().Count(p => p.Content is GridCellDefinition) == 4, "overlapped cells remain present");
            model.ColumnCount = 3; model.EqualColumnWidths = true; model.EqualRowHeights = true;
            model.Cells.Single(cell => cell.Row == 0 && cell.Column == 1).ColumnSpan = 2;
            pixels = Snapshot();
            Check(Red(pixels, 40, 2) > 200 && Alpha(pixels, 120, 2) > 200 && Red(pixels, 120, 2) == 0, "later equally sized span takes precedence only where spans overlap");
            Check(!overlay.IsHitTestVisible, "border overlay does not intercept cell input");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }
}
