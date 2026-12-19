using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using GridControl;
using VariabeleManager;

internal static class GridCellFitChecks
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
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
        var grid = new GridControlViewModel(variables) { Width = 400, Height = 300, RowCount = 1, ColumnCount = 1, BorderWidth = 0 };
        grid.Bindings[nameof(grid.BorderWidth)].PropertyName = "";
        var cell = grid.Cells[0];
        cell.Padding = 0; cell.BorderWidth = 0;
        var child = new BaseControlViewModel(variables) { Width = 200, Height = 100, KeepAspectRatio = true };
        child.Bindings[nameof(child.Width)].PropertyName = "";
        child.Bindings[nameof(child.Height)].PropertyName = "";
        child.Bindings[nameof(child.KeepAspectRatio)].PropertyName = "";
        child.OnDocumentItemReattached();
        grid.Children.Add(child);
        var key = new DataTemplateKey(typeof(BaseControlViewModel));
        var resources = Application.Current.Resources;
        var previous = resources.Contains(key) ? resources[key] : null;
        resources[key] = new DataTemplate(typeof(BaseControlViewModel)) { VisualTree = new FrameworkElementFactory(typeof(BaseControlDocumentView)) };
        var view = new GridDocumentView { DataContext = grid };
        var window = new Window { Content = view, Width = 650, Height = 500, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            Check(!Descendants(view).OfType<ResponsiveFitHost>().Any(), "fit disabled by default");
            child.FitToGridCell = true; Pump();
            void FitSize(double width, double height)
            {
                var host = Descendants(view).OfType<ResponsiveFitHost>().First();
                var control = Descendants(host).OfType<BaseControl>().Single();
                Check(Math.Abs(control.ActualWidth - width) < 1 && Math.Abs(control.ActualHeight - height) < 1, $"fit size: expected {width}x{height}, got {control.ActualWidth}x{control.ActualHeight}");
                Check(child.Width == 200 && child.Height == 100, "stored dimensions unchanged");
            }
            FitSize(400, 200);
            var fittedControl = Descendants(Descendants(view).OfType<ResponsiveFitHost>().First()).OfType<BaseControl>().Single();
            Check(fittedControl.RenderTransform.Value.IsIdentity && fittedControl.FontSize == SystemFonts.MessageFontSize, "fit resizes layout without scaling text or visuals");
            child.KeepAspectRatio = false; Pump(); FitSize(400, 300);
            child.MarginLeft = 10; child.MarginRight = 20; child.MarginTop = 5; child.MarginBottom = 15; Pump(); FitSize(370, 280);
            child.MarginLeft = 0; child.MarginRight = 0; child.MarginTop = 0; child.MarginBottom = 0;
            child.KeepAspectRatio = true; Pump(); FitSize(400, 200);
            variables.Set("fitWidth", 100d); child.Bindings[nameof(child.Width)].PropertyName = "fitWidth"; Pump(); FitSize(300, 300);
            variables.Set("fitWidth", 50d); Pump(); FitSize(150, 300);
            child.Bindings[nameof(child.Width)].PropertyName = ""; Pump(); FitSize(400, 200);
            variables.Set("fitAspect", false); child.Bindings[nameof(child.KeepAspectRatio)].PropertyName = "fitAspect"; Pump(); FitSize(400, 300);
            variables.Set("fitAspect", true); Pump(); FitSize(400, 200);
            child.Bindings[nameof(child.KeepAspectRatio)].PropertyName = "";
            child.Width = double.NaN; Pump();
            Check(Math.Abs(fittedControl.ActualWidth - 400) < 1 && Math.Abs(fittedControl.ActualHeight - 300) < 1, "automatic dimension fills when no explicit aspect ratio is available");
            child.Width = 200; Pump(); FitSize(400, 200);
            grid.ColumnCount = 2; Pump(); FitSize(200, 100);
            cell.ColumnSpan = 2; Pump(); FitSize(400, 200);
            cell.Padding = 10; Pump(); FitSize(380, 190);
            cell.Padding = 0;
            grid.Width = 100; Pump(); FitSize(100, 50);
            grid.Width = 400; grid.Height = 100; Pump(); FitSize(200, 100);
            cell.Orientation = CellOrientation.Horizontal; Pump(); FitSize(200, 100);
            cell.Panel = CellPanelKind.Wrap; Pump(); FitSize(200, 100);
            cell.Orientation = CellOrientation.Vertical; Pump(); FitSize(200, 100);
            child.Bindings[nameof(child.FitToGridCell)].PropertyName = "fit"; Pump();
            Check(!Descendants(view).OfType<ResponsiveFitHost>().Any(), "variable disables fit");
            variables.Set("fit", true); Pump(); FitSize(200, 100);
            cell.Panel = CellPanelKind.Stack; cell.Orientation = CellOrientation.Vertical; grid.Height = 300; Pump();
            var second = new BaseControlViewModel(variables) { Width = 100, Height = 50, FitToGridCell = true };
            second.Bindings[nameof(second.Width)].PropertyName = ""; second.Bindings[nameof(second.Height)].PropertyName = "";
            grid.Children.Add(second); Pump();
            var boxes = Descendants(view).OfType<ResponsiveFitHost>().ToArray();
            Check(boxes.Length == 2 && Math.Abs(boxes[0].ActualHeight - 150) < 1 && Math.Abs(boxes[1].ActualHeight - 150) < 1, "fitting stack children share the cell");
            second.FitToGridCell = false; Pump();
            boxes = Descendants(view).OfType<ResponsiveFitHost>().ToArray();
            var panel = Descendants(view).OfType<FitCellStackPanel>().Single(panel => panel.Children.Count == 2);
            var siblingSize = panel.Children[1].DesiredSize.Height;
            var fitSlot = LayoutInformation.GetLayoutSlot((FrameworkElement)panel.Children[0]);
            Check(boxes.Length == 1 && Math.Abs(fitSlot.Height - (300 - siblingSize)) < 1 && siblingSize > 0, $"natural-size sibling reserves space: fit slot={fitSlot.Height}, sibling={siblingSize}");
            second.FitToGridCell = true; cell.Orientation = CellOrientation.Horizontal; Pump();
            boxes = Descendants(view).OfType<ResponsiveFitHost>().ToArray();
            Check(boxes.Length == 2 && Math.Abs(boxes[0].ActualWidth - 200) < 1 && Math.Abs(boxes[1].ActualWidth - 200) < 1, "horizontal stack shares remaining width");
            grid.Children.Remove(second); Pump();
            Check(Descendants(view).OfType<ResponsiveFitHost>().Count() == 1, "removing a fitting child restores the available space");
        }
        finally
        {
            child.OnDocumentItemDetached(); window.Close();
            if (previous is null) resources.Remove(key); else resources[key] = previous;
        }
    }
}
