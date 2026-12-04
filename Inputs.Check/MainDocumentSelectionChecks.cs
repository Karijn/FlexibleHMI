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
            if (method.Name == "GetProperties") return Array.Empty<TreeDocumentProperty>();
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
            DispatchProxy.Create<ITreeDocumentProperties, Fake<ITreeDocumentProperties>>(), settings, creators);
        var grid = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
        var nested = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
        var child = new Node("child") { Name = "Child" };
        var root = new Node("root") { Name = "Root" };
        grid.Children.Add(nested); nested.Children.Add(child);
        model.RootItems.Add(grid); model.RootItems.Add(root);
        var resources = Application.Current.Resources;
        var gridKey = new DataTemplateKey(grid.GetType()); var nodeKey = new DataTemplateKey(typeof(Node));
        var oldGrid = resources.Contains(gridKey) ? resources[gridKey] : null;
        var oldNode = resources.Contains(nodeKey) ? resources[nodeKey] : null;
        resources[gridKey] = new DataTemplate(grid.GetType()) { VisualTree = new FrameworkElementFactory(typeof(GridContainerView)) };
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
            void Click(DependencyObject source, TreeItemNode expected)
            {
                var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent, Source = source };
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
            Click(button, child);
            var gridViews = Descendants(document).OfType<GridContainerView>().ToList();
            var nestedView = gridViews.Single(item => ReferenceEquals(item.DataContext, nested));
            var outerView = gridViews.Single(item => ReferenceEquals(item.DataContext, grid));
            var handle = Descendants(nestedView).OfType<Border>().Single(item => Equals(item.ToolTip, "Drag to move; hold Ctrl to copy"));
            Click(handle, child);
            Click(Descendants(nestedView).OfType<Grid>().Single(item => item.Name == "GridContent" && ReferenceEquals(item.DataContext, nested)), nested);
            Click(Descendants(outerView).OfType<Grid>().Single(item => item.Name == "GridContent" && ReferenceEquals(item.DataContext, grid)), grid);
            var rootButton = Descendants(document).OfType<Button>().Single(item => ReferenceEquals(item.DataContext, root));
            Click(rootButton, root);
            var inner = new Border { DataContext = new object(), Background = Brushes.Transparent, Width = 20, Height = 20 };
            button.Content = inner; Pump();
            bool reachedButton = false;
            button.AddHandler(Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler((_, _) => reachedButton = true));
            var routed = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent };
            inner.RaiseEvent(routed); Pump();
            Check(reachedButton && ReferenceEquals(model.SelectedTreeItem, child), "routed input with a nested data context selects the child and reaches the button");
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
            if (oldNode is null) resources.Remove(nodeKey); else resources[nodeKey] = oldNode;
        }
    }
}
