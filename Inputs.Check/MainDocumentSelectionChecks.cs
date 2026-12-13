using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Containers.UI;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.Templates;
using FlexibleHMI.ViewModels;
using FlexibleHMI.Views;
using GridControl;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class MainDocumentSelectionChecks
{
    public class Fake<T> : DispatchProxy where T : class
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == "get_RecentFiles") return Array.Empty<string>();
            if (method.Name == "Confirm") return true;
            if (method.ReturnType == typeof(void)) return null;
            return method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null;
        }
    }

    public class SettingsFake : Fake<IUserSettingsService>
    {
        private bool _expanded;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == "get_LeftPanelWidth") return 250d;
            if (method.Name == "get_IsLeftPanelExpanded") return _expanded;
            if (method.Name == "set_IsLeftPanelExpanded") { _expanded = (bool)args![0]!; return null; }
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

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static MouseButtonEventArgs MouseDown(RoutedEvent routedEvent, int count, object? source = null)
    {
        var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routedEvent };
        typeof(MouseButtonEventArgs).GetProperty(nameof(MouseButtonEventArgs.ClickCount))!.SetValue(args, count);
        if (source is not null) args.Source = source;
        return args;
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
        var services = new ServiceCollection();
        services.AddSingleton<IVariableHandler>(new VariableHandler());
        new AddinRegistrator().RegisterAddIn(services);
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        foreach (var kind in kinds) services.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Node((string)key!));
        using var provider = services.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var settings = DispatchProxy.Create<IUserSettingsService, SettingsFake>();
        var model = new MainWindowViewModel(DispatchProxy.Create<IConfirmationService, Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, Fake<IThemeService>>(), DispatchProxy.Create<ITreeDocumentService, Fake<ITreeDocumentService>>(),
            new EmptyTreeDocumentVariabeles(), settings, creators);
        var grid = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
        var nested = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
        var child = new Node("child") { Name = "Child" };
        var root = new Node("root") { Name = "Root" };
        var cellGrid = new GridControlViewModel(provider.GetRequiredService<IVariableHandler>());
        var cellChild = new Node("cell-child") { Name = "Cell child" };
        grid.Children.Add(nested); nested.Children.Add(child); cellGrid.Children.Add(cellChild);
        model.RootItems.Add(grid); model.RootItems.Add(root); model.RootItems.Add(cellGrid);
        var resources = Application.Current.Resources;
        var gridKey = new DataTemplateKey(grid.GetType()); var nodeKey = new DataTemplateKey(typeof(Node));
        var cellGridKey = new DataTemplateKey(typeof(GridControlViewModel));
        var oldGrid = resources.Contains(gridKey) ? resources[gridKey] : null;
        var oldNode = resources.Contains(nodeKey) ? resources[nodeKey] : null;
        var oldCellGrid = resources.Contains(cellGridKey) ? resources[cellGridKey] : null;
        resources[gridKey] = new DataTemplate(grid.GetType()) { VisualTree = new FrameworkElementFactory(typeof(GridContainerView)) };
        resources[cellGridKey] = new DataTemplate(typeof(GridControlViewModel)) { VisualTree = new FrameworkElementFactory(typeof(GridDocumentView)) };
        resources[nodeKey] = new DataTemplate(typeof(Node)) { VisualTree = new FrameworkElementFactory(typeof(Button)) };
        var selector = new ViewTemplateSelector(ViewKind.MainView, [], new DataTemplate());
        var window = new MainWindow(model, settings, selector, selector) { Width = 1000, Height = 750, ShowInTaskbar = false };
        window.Show();
        try
        {
            model.IsLeftExpanded = true;
            Pump();
            var document = (ItemsControl)window.FindName("MainDocument");
            var tree = (TreeView)window.FindName("ItemTree");
            Check(Descendants(window).OfType<TabItem>().Any(item => Equals(item.Header, "Variable Manager")), "main window exposes the Variable Manager tab");
            void Click(DependencyObject source, TreeItemNode expected, int count = 2)
            {
                var args = MouseDown(UIElement.PreviewMouseLeftButtonDownEvent, count, source);
                document.RaiseEvent(args);
                Check(ReferenceEquals(model.SelectedTreeItem, expected), "selection happens during the preview event");
                Pump();
                Check(!args.Handled, "selection must not consume input");
                Check(ReferenceEquals(model.SelectedTreeItem, expected) && expected.IsCurrent, $"click selects closest object: expected {expected.Name} ({expected.Kind}), got {model.SelectedTreeItem?.Name} ({model.SelectedTreeItem?.Kind})");
                if (model.IsEditMode)
                    Check(ReferenceEquals(tree.SelectedItem, expected), $"tree selection follows {expected.Name}; selected={((TreeItemNode?)tree.SelectedItem)?.Name}");
                Check(ReferenceEquals(((ContentControl)window.FindName("SecondContent")).Content, expected), "details follow selection");
            }
            var button = Descendants(document).OfType<Button>().Single(item => ReferenceEquals(item.DataContext, child));
            var rootButton = Descendants(document).OfType<Button>().Single(item => ReferenceEquals(item.DataContext, root));
            Click(rootButton, root, 1);
            var single = MouseDown(UIElement.PreviewMouseLeftButtonDownEvent, 1, button);
            document.RaiseEvent(single); Pump();
            Check(ReferenceEquals(model.SelectedTreeItem, root) && !single.Handled, "single click inside grid does not select or consume input");
            Click(button, child);
            var gridViews = Descendants(document).OfType<GridContainerView>().ToList();
            var nestedView = gridViews.Single(item => ReferenceEquals(item.DataContext, nested));
            var outerView = gridViews.Single(item => ReferenceEquals(item.DataContext, grid));
            single = MouseDown(UIElement.PreviewMouseLeftButtonDownEvent, 1, outerView);
            document.RaiseEvent(single); Pump();
            Check(ReferenceEquals(model.SelectedTreeItem, child) && !single.Handled, "single click on grid does not select it");
            var handle = Descendants(nestedView).OfType<Border>().Single(item => Equals(item.ToolTip, "Drag to move; hold Ctrl to copy"));
            Click(handle, child);
            Click(Descendants(nestedView).OfType<Grid>().Single(item => item.Name == "GridContent" && ReferenceEquals(item.DataContext, nested)), nested);
            Click(Descendants(outerView).OfType<Grid>().Single(item => item.Name == "GridContent" && ReferenceEquals(item.DataContext, grid)), grid);
            Click(rootButton, root, 1);
            var cellView = Descendants(document).OfType<GridDocumentView>().Single();
            var cellButton = Descendants(cellView).OfType<Button>().Single(item => ReferenceEquals(item.DataContext, cellChild));
            single = MouseDown(UIElement.PreviewMouseLeftButtonDownEvent, 1, cellButton);
            document.RaiseEvent(single); Pump();
            Check(ReferenceEquals(model.SelectedTreeItem, root) && !single.Handled, "single click in cell grid preserves selection and input");
            Click(cellButton, cellChild);
            single = MouseDown(UIElement.PreviewMouseLeftButtonDownEvent, 1, cellView);
            document.RaiseEvent(single); Pump();
            Check(ReferenceEquals(model.SelectedTreeItem, cellChild) && !single.Handled, "single click on cell grid does not select it");
            Click(cellView, cellGrid);
            Click(rootButton, root, 1);
            var inner = new Border { DataContext = new object(), Background = Brushes.Transparent, Width = 20, Height = 20 };
            button.Content = inner; Pump();
            bool reachedButton = false;
            button.AddHandler(Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler((_, _) => reachedButton = true));
            var routed = MouseDown(Mouse.PreviewMouseDownEvent, 1);
            inner.RaiseEvent(routed); Pump();
            Check(reachedButton && ReferenceEquals(model.SelectedTreeItem, root), "single routed input reaches the button without selecting the child");
            routed = MouseDown(Mouse.PreviewMouseDownEvent, 2);
            inner.RaiseEvent(routed); Pump();
            Check(reachedButton && ReferenceEquals(model.SelectedTreeItem, child), "double routed input with nested data context selects the child and reaches the button");
            model.IsLeftExpanded = false; Pump();
            Click(rootButton, root);
            model.IsLeftExpanded = true; Pump();
            Check(ReferenceEquals(tree.SelectedItem, root), "reopening the tree restores the document selection");
            model.IsEditMode = false; Pump();
            Click(button, child);
            var emptyArgs = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent, Source = document };
            document.RaiseEvent(emptyArgs); Pump();
            Check(ReferenceEquals(model.SelectedTreeItem, child), "blank document space does not change selection");
            model.IsEditMode = true; Pump();
            Check(ReferenceEquals(tree.SelectedItem, child), "returning to edit mode restores the document selection");
        }
        finally
        {
            window.Close();
            if (oldGrid is null) resources.Remove(gridKey); else resources[gridKey] = oldGrid;
            if (oldCellGrid is null) resources.Remove(cellGridKey); else resources[cellGridKey] = oldCellGrid;
            if (oldNode is null) resources.Remove(nodeKey); else resources[nodeKey] = oldNode;
        }
    }
}
