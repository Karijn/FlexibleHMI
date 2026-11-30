using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.Templates;
using FlexibleHMI.ViewModels;
using FlexibleHMI.Views;
using Microsoft.Extensions.DependencyInjection;

internal static class RightPanelChecks
{
    public class SettingsFake : GridDragChecks.Fake<IUserSettingsService>
    {
        private double _rightWidth = 300;
        private bool _rightExpanded;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == "get_RightPanelWidth") return _rightWidth;
            if (method.Name == "set_RightPanelWidth") { _rightWidth = (double)args![0]!; return null; }
            if (method.Name == "get_IsRightPanelExpanded") return _rightExpanded;
            if (method.Name == "set_IsRightPanelExpanded") { _rightExpanded = (bool)args![0]!; return null; }
            return base.Invoke(method, args);
        }
    }

    private sealed class Node(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => -1;
        public override string ChildRule => "Children";
        public override TreeItemNode Copy() => Copy(new Node(kind));
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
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

    public static void Run()
    {
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        var registrations = new ServiceCollection();
        foreach (var kind in kinds) registrations.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Node((string)key!));
        using var provider = registrations.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var settings = DispatchProxy.Create<IUserSettingsService, SettingsFake>();
        var model = new MainWindowViewModel(
            DispatchProxy.Create<IConfirmationService, GridDragChecks.Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, GridDragChecks.Fake<IThemeService>>(),
            DispatchProxy.Create<ITreeDocumentService, GridDragChecks.Fake<ITreeDocumentService>>(),
            DispatchProxy.Create<ITreeDocumentProperties, GridDragChecks.Fake<ITreeDocumentProperties>>(), settings, creators);
        var selector = new ViewTemplateSelector(ViewKind.MainView, [], new DataTemplate());
        var window = new MainWindow(model, settings, selector, selector) { Width = 900, Height = 700, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var column = (ColumnDefinition)window.FindName("RightPanelColumn");
            var panel = Descendants(window).OfType<Expander>().Single(item => item.ExpandDirection == ExpandDirection.Left);
            panel.IsExpanded = true; Pump();
            Check(column.Width.IsAbsolute && Math.Abs(column.ActualWidth - 300) < 1, "right panel opens at saved width");
            var content = (ContentControl)window.FindName("SecondContent");
            var inner = new Expander { Header = "Settings", Content = new Border { Width = 700, Height = 30 } };
            content.ContentTemplateSelector = null;
            content.Content = inner;
            Pump();
            inner.IsExpanded = true; Pump();
            inner.IsExpanded = false; Pump();
            Check(column.Width.IsAbsolute && Math.Abs(column.ActualWidth - 300) < 1 && Math.Abs(model.RightPanelWidth - 300) < 1 && model.StatusText == "Right panel opened", "nested groups cannot change panel width, saved width or status");
            inner.IsExpanded = true; Pump();
            Check(column.Width.IsAbsolute && Math.Abs(column.ActualWidth - 300) < 1, "wide nested content does not grow the panel");
            column.Width = new GridLength(370); Pump();
            var splitter = Descendants(window).OfType<GridSplitter>().Single(item => Grid.GetColumn(item) == 3);
            splitter.RaiseEvent(new DragCompletedEventArgs(0, 0, false) { RoutedEvent = Thumb.DragCompletedEvent }); Pump();
            Check(Math.Abs(model.RightPanelWidth - 370) < 1, "splitter resize stores the new width");
            inner.IsExpanded = false; inner.IsExpanded = true; Pump();
            Check(column.Width.IsAbsolute && Math.Abs(column.ActualWidth - 370) < 1 && Math.Abs(model.RightPanelWidth - 370) < 1, "nested groups retain resized width");
            panel.IsExpanded = false; Pump();
            Check(column.Width.IsAuto && Math.Abs(model.RightPanelWidth - 370) < 1, "collapsing panel stores its width");
            panel.IsExpanded = true; Pump();
            Check(column.Width.IsAbsolute && Math.Abs(column.ActualWidth - 370) < 1, "reopening panel restores resized width");
            model.IsEditMode = false; Pump(); model.IsEditMode = true; Pump();
            Check(column.Width.IsAbsolute && Math.Abs(column.ActualWidth - 370) < 1, "edit mode restores panel width");
        }
        finally { window.Close(); }
    }
}
