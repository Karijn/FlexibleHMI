using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Containers.UI;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager;

internal static class BaseControlGridFitChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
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
        variables.Set("fit", false);
        var model = new BaseControlViewModel(variables) { Width = 200, Height = 100, KeepAspectRatio = true };
        model.Bindings[nameof(model.Width)].PropertyName = "";
        model.Bindings[nameof(model.Height)].PropertyName = "";
        model.Bindings[nameof(model.KeepAspectRatio)].PropertyName = "";
        model.OnDocumentItemReattached();
        var type = typeof(GridContainerView).Assembly.GetType("Containers.UI.GridContainerViewModel", true)!;
        var grid = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        void Set(string property, object value) => type.GetProperty(property)!.SetValue(grid, value);
        Set("RowCount", 1); Set("ColumnCount", 1); Set("Width", 400d); Set("Height", 300d); Set("ShowGrabber", false);
        grid.Children.Add(model);
        var resources = Application.Current.Resources;
        var key = new DataTemplateKey(typeof(BaseControlViewModel));
        var old = resources.Contains(key) ? resources[key] : null;
        resources[key] = new DataTemplate(typeof(BaseControlViewModel)) { VisualTree = new FrameworkElementFactory(typeof(BaseControlDocumentView)) };
        var view = new GridContainerView { DataContext = grid };
        var window = new Window { Content = view, Width = 600, Height = 500, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            Check(!Descendants(view).OfType<ResponsiveFitHost>().Any(), "fit is disabled by default");
            model.FitToGridCell = true; Pump();
            void CheckSize(double width, double height)
            {
                var host = Descendants(view).OfType<ResponsiveFitHost>().Single();
                var control = Descendants(host).OfType<BaseControl>().Single();
                Check(Math.Abs(control.ActualWidth - width) < 1 && Math.Abs(control.ActualHeight - height) < 1, $"fit size: expected {width}x{height}, got {control.ActualWidth}x{control.ActualHeight}");
                Check(model.Width == 200 && model.Height == 100, "fit does not mutate dimensions");
            }
            CheckSize(400, 200);
            model.KeepAspectRatio = false; Pump(); CheckSize(400, 300);
            model.KeepAspectRatio = true; Pump(); CheckSize(400, 200);
            Set("ColumnCount", 2); Pump(); CheckSize(200, 100);
            var cells = (System.Collections.IEnumerable)type.GetProperty("Cells")!.GetValue(grid)!;
            var cell = cells.Cast<object>().Single();
            cell.GetType().GetProperty("ColumnSpan")!.SetValue(cell, 2); Pump(); CheckSize(400, 200);
            Set("Width", 100d); Pump(); CheckSize(100, 50);
            Set("Width", 400d); Set("Height", 100d); Pump(); CheckSize(200, 100);
            Set("ShowGrabber", true); Pump();
            var boxWithGrabber = Descendants(view).OfType<ResponsiveFitHost>().Single();
            Check(boxWithGrabber.ActualHeight < 100 && boxWithGrabber.ActualHeight > 0, "grabber reduces available height");
            CheckSize(boxWithGrabber.ActualHeight * 2, boxWithGrabber.ActualHeight);
            Set("ShowGrabber", false); Pump(); CheckSize(200, 100);
            var saved = model.SaveDocumentData();
            var copy = (BaseControlViewModel)model.Copy();
            Check(copy.FitToGridCell && copy.SaveDocumentData().GetRawText() == saved.GetRawText(), "fit survives copy");
            var legacy = JsonNode.Parse(saved.GetRawText())!.AsObject(); legacy.Remove("FitToGridCell");
            var restored = new BaseControlViewModel(variables); restored.LoadDocumentData(JsonSerializer.SerializeToElement(legacy));
            Check(!restored.FitToGridCell, "legacy documents default to disabled");
            model.Bindings[nameof(model.FitToGridCell)].PropertyName = "fit"; Pump();
            Check(!Descendants(view).OfType<ResponsiveFitHost>().Any(), "property can disable fit");
            variables.Set("fit", true); Pump(); CheckSize(200, 100);
            Check(model.GetPropertyReferences().Any(reference => reference.PropertyName == "fit"), "fit property usage is reported");
            saved = model.SaveDocumentData(); restored.LoadDocumentData(saved);
            Check(restored.FitToGridCell && restored.Bindings[nameof(model.FitToGridCell)].PropertyName == "fit", "fit value and source survive load");
            model.Bindings[nameof(model.FitToGridCell)].PropertyName = ""; model.FitToGridCell = false; Pump();
            Check(!Descendants(view).OfType<ResponsiveFitHost>().Any(), "disabling fit restores original host");
        }
        finally
        {
            model.OnDocumentItemDetached(); window.Close();
            if (old is null) resources.Remove(key); else resources[key] = old;
        }
    }
}
