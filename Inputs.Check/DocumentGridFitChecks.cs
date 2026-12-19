using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.Templates;
using FlexibleHMI.ViewModels;
using FlexibleHMI.Views;
using GridControl;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager;

internal static class DocumentGridFitChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        yield return node;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            foreach (var child in Descendants(VisualTreeHelper.GetChild(node, i))) yield return child;
    }

    private sealed class Manager(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => -1;
        public override string ChildRule => "Children";
        public override TreeItemNode Copy() => Copy(new Manager(kind));
    }

    public static void Run()
    {
        var services = new ServiceCollection();
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        foreach (var kind in kinds) services.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Manager((string)key!));
        using var provider = services.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var settings = System.Reflection.DispatchProxy.Create<IUserSettingsService, DocumentSizeViewChecks.Fake<IUserSettingsService>>();
        var variables = new VariableHandler();
        var model = new MainWindowViewModel(System.Reflection.DispatchProxy.Create<IConfirmationService, DocumentSizeViewChecks.Fake<IConfirmationService>>(),
            System.Reflection.DispatchProxy.Create<IThemeService, DocumentSizeViewChecks.Fake<IThemeService>>(),
            System.Reflection.DispatchProxy.Create<ITreeDocumentService, DocumentSizeViewChecks.Fake<ITreeDocumentService>>(),
            new EmptyTreeDocumentVariabeles(), settings, creators, variables: variables);
        model.DocumentSize.Width = 400; model.DocumentSize.Height = 300;
        var grid = new GridControlViewModel(variables) { Width = 200, Height = 100, RowCount = 1, ColumnCount = 1, KeepAspectRatio = true };
        grid.Bindings[nameof(grid.KeepAspectRatio)].PropertyName = "";
        grid.OnDocumentItemReattached();
        model.RootItems.Add(grid);
        var key = new DataTemplateKey(typeof(GridControlViewModel));
        var resources = Application.Current.Resources;
        var old = resources.Contains(key) ? resources[key] : null;
        resources[key] = new DataTemplate(typeof(GridControlViewModel)) { VisualTree = new FrameworkElementFactory(typeof(GridDocumentView)) };
        var selector = new ViewTemplateSelector(ViewKind.MainView, [], new DataTemplate());
        var window = new MainWindow(model, settings, selector, selector, variables) { Width = 900, Height = 700, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var document = (ItemsControl)window.FindName("MainDocument");
            Check(!Descendants(document).OfType<ResponsiveFitHost>().Any(), "root fit is disabled by default");
            grid.FitToGridCell = true; Pump();
            void FitSize(double width, double height)
            {
                var host = Descendants(document).OfType<ResponsiveFitHost>().Single();
                var board = Descendants(host).OfType<BaseControl>().First();
                Check(Math.Abs(board.ActualWidth - width) < 1 && Math.Abs(board.ActualHeight - height) < 1, $"root fit expected {width}x{height}, got {board.ActualWidth}x{board.ActualHeight}");
                Check(grid.Width == 200 && grid.Height == 100, "fit preserves saved grid dimensions");
            }
            FitSize(400, 200);
            grid.KeepAspectRatio = false; Pump(); FitSize(400, 300);
            grid.KeepAspectRatio = true; Pump(); FitSize(400, 200);
            model.DocumentSize.Width = 100; Pump(); FitSize(100, 50);
            model.DocumentSize.Width = 400; model.DocumentSize.Height = 100; Pump(); FitSize(200, 100);
            model.DocumentSize.Height = 300;
            model.DocumentSize.Appearance.Margin = 10; model.DocumentSize.Appearance.Padding = 8; model.DocumentSize.Appearance.BorderWidth = 2;
            Pump(); FitSize(360, 180);
            variables.Set("rootFit", false); grid.Bindings[nameof(grid.FitToGridCell)].PropertyName = "rootFit"; Pump();
            Check(!Descendants(document).OfType<ResponsiveFitHost>().Any(), "variable disables root fit");
            variables.Set("rootFit", true); Pump(); FitSize(360, 180);
            var second = new GridControlViewModel(variables) { Width = 200, Height = 100, RowCount = 1, ColumnCount = 1, FitToGridCell = true };
            model.RootItems.Add(second); Pump();
            var panel = Descendants(document).OfType<FitCellStackPanel>().First();
            var firstItem = (FrameworkElement)panel.Children.Cast<UIElement>().First(item => ((FrameworkElement)item).DataContext == grid);
            var secondItem = (FrameworkElement)panel.Children.Cast<UIElement>().First(item => ((FrameworkElement)item).DataContext == second);
            var firstSlot = LayoutInformation.GetLayoutSlot(firstItem);
            var secondSlot = LayoutInformation.GetLayoutSlot(secondItem);
            Check(Math.Abs(firstSlot.Height - 130) < 1 && Math.Abs(secondSlot.Height - 130) < 1, "fitting root controls share the available height");
            second.FitToGridCell = false; Pump();
            firstSlot = LayoutInformation.GetLayoutSlot(firstItem);
            Check(Math.Abs(firstSlot.Height - (260 - secondItem.DesiredSize.Height)) < 1 && secondItem.DesiredSize.Height > 0, "non-fitting root control reserves its natural height");
            model.RootItems.Remove(second); Pump(); FitSize(360, 180);
            ((Slider)window.FindName("DocumentZoom")).Value = 2; Pump(); FitSize(360, 180);
            var menu = (MenuItem)window.FindName("FullScreenMenuItem");
            menu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump(); FitSize(360, 180);
            menu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump(); FitSize(360, 180);
            grid.Bindings[nameof(grid.FitToGridCell)].PropertyName = ""; grid.FitToGridCell = false; Pump();
            Check(!Descendants(document).OfType<ResponsiveFitHost>().Any(), "disabling root fit restores the ordinary layout");
        }
        finally
        {
            grid.OnDocumentItemDetached(); window.Close();
            if (old is null) resources.Remove(key); else resources[key] = old;
        }
    }
}
