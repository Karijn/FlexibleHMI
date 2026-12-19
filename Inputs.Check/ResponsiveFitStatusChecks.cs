using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using GridControl;
using PointViewers;
using VariabeleManager;

internal static class ResponsiveFitStatusChecks
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        yield return node;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            foreach (var child in Descendants(VisualTreeHelper.GetChild(node, i))) yield return child;
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        var grid = new GridControlViewModel(variables) { Width = 400, Height = 300, RowCount = 1, ColumnCount = 1, BorderWidth = 0 };
        grid.Bindings[nameof(grid.BorderWidth)].PropertyName = "";
        grid.Cells[0].Padding = 0; grid.Cells[0].BorderWidth = 0;
        var model = new Points2DViewModel(variables) { Width = 200, Height = 100, FitToGridCell = true, KeepAspectRatio = false };
        model.Bindings[nameof(model.Width)].PropertyName = ""; model.Bindings[nameof(model.Height)].PropertyName = "";
        model.Bindings[nameof(model.KeepAspectRatio)].PropertyName = "";
        model.OnDocumentItemReattached(); grid.Children.Add(model);
        var key = new DataTemplateKey(typeof(Points2DViewModel));
        var resources = Application.Current.Resources;
        var old = resources.Contains(key) ? resources[key] : null;
        resources[key] = new DataTemplate(typeof(Points2DViewModel)) { VisualTree = new FrameworkElementFactory(typeof(PointViewerDocumentView)) };
        var view = new GridDocumentView { DataContext = grid };
        var window = new Window { Content = view, Width = 600, Height = 500, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var host = Descendants(view).OfType<ResponsiveFitHost>().Single();
            var control = Descendants(host).OfType<BaseControl>().Single();
            Check(Math.Abs(control.ActualHeight - 300) < 1, $"viewer fills cell when status is empty: {control.ActualHeight}");
            model.DirectJson = "invalid"; Pump();
            var panel = Descendants(host).OfType<ResponsiveFitStatusPanel>().Single();
            var status = (TextBlock)panel.Children[1];
            Check(status.Text.Length > 0 && status.ActualHeight > 0, "invalid data reports a visible status");
            Check(Math.Abs(control.ActualHeight + status.ActualHeight - 300) < 1, $"status fits within cell: control={control.ActualHeight}, status={status.ActualHeight}");
            model.DirectJson = "[]"; Pump();
            Check(Math.Abs(control.ActualHeight - 300) < 1, "clearing status restores available height");
        }
        finally
        {
            model.OnDocumentItemDetached(); window.Close();
            if (old is null) resources.Remove(key); else resources[key] = old;
        }
    }
}
