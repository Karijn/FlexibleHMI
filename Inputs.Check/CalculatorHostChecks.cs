using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Calculator.UI;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.Templates;
using FlexibleHMI.ViewModels;
using FlexibleHMI.Views;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager;

internal static class CalculatorHostChecks
{
    private sealed class Manager(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => -1;
        public override string ChildRule => "Children";
        public override TreeItemNode Copy() => Copy(new Manager(kind));
    }
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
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
        for (int i = 0; i < 80; i++) variables.Set($"Property{i:D3}", i);
        var registry = new StructTypeRegistry(variables);
        var services = new ServiceCollection();
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        foreach (var kind in kinds)
        {
            if (kind == "calculation") services.AddKeyedTransient<TreeItemNode>(kind, (_, _) => new CalculatorViewModel(variables, registry));
            else services.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Manager((string)key!));
        }
        using var provider = services.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var settings = DispatchProxy.Create<IUserSettingsService, DocumentSizeViewChecks.Fake<IUserSettingsService>>();
        var model = new MainWindowViewModel(DispatchProxy.Create<IConfirmationService, DocumentSizeViewChecks.Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, DocumentSizeViewChecks.Fake<IThemeService>>(), DispatchProxy.Create<ITreeDocumentService, DocumentSizeViewChecks.Fake<ITreeDocumentService>>(),
            new EmptyTreeDocumentVariabeles(), settings, creators, variables: variables);
        var resources = Application.Current.Resources;
        var templateKey = new DataTemplateKey(typeof(CalculatorViewModel));
        var oldTemplate = resources.Contains(templateKey) ? resources[templateKey] : null;
        new DataTemplateManager(new ResourceDictionary()).RegisterDataTemplate<CalculatorViewModel, CalculatorView>();
        var selector = new ViewTemplateSelector(ViewKind.MainView, [], new DataTemplate());
        var window = new MainWindow(model, settings, selector, selector, variables) { Width = 1000, Height = 700, ShowInTaskbar = false };
        window.Show();
        try
        {
            var tabs = (TabControl)window.FindName("DocumentTabs");
            var tab = tabs.Items.OfType<TabItem>().Single(item => Equals(item.Header, "Calculator"));
            tabs.SelectedItem = tab; Pump();
            var view = Descendants(window).OfType<CalculatorView>().Single();
            var list = (ListBox)view.FindName("AvailablePropertiesList");
            var scroll = Descendants(list).OfType<ScrollViewer>().First();
            Check(view.ActualHeight > 200 && view.ActualHeight <= tabs.ActualHeight && scroll.ScrollableHeight > 0, "main window constrains calculator and scrolls the variable list");
            var propertyPane = (Expander)view.FindName("PropertiesExpander");
            var propertySplitter = (GridSplitter)view.FindName("PropertiesSplitter");
            double propertyWidth = propertyPane.ActualWidth;
            propertySplitter.Focus();
            propertySplitter.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, System.Windows.Input.Keyboard.PrimaryDevice.ActiveSource!, Environment.TickCount, System.Windows.Input.Key.Left) { RoutedEvent = System.Windows.Input.Keyboard.KeyDownEvent }); Pump();
            Check(propertyPane.ActualWidth > propertyWidth, "properties pane resizes in the application");
            propertyPane.IsExpanded = false; Pump();
            Check(!list.IsVisible && !propertySplitter.IsVisible, "properties pane collapses in the application");
            propertyPane.IsExpanded = true; Pump();
            Check(list.IsVisible && scroll.ScrollableHeight > 0, "properties pane reopens with scrolling");
            window.Width = 750; Pump();
            Check(propertyPane.IsVisible && propertyPane.ActualWidth >= 129 && ((ScrollViewer)view.FindName("CalculationsScroll")).ActualWidth >= 159, "narrowing the application retains both panes");
            window.Width = 1000; Pump();
            var help = Descendants(view).OfType<Expander>().Single(item => Equals(item.Header, "Expression help"));
            help.IsExpanded = true; Pump();
            Check(((ScrollViewer)view.FindName("HelpScroll")).IsVisible && scroll.ScrollableHeight > 0, "help and variable scrolling work in the real calculator tab");
            var splitter = (GridSplitter)view.FindName("HelpSplitter");
            double height = help.ActualHeight;
            splitter.Focus();
            splitter.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, System.Windows.Input.Keyboard.PrimaryDevice.ActiveSource!, Environment.TickCount, System.Windows.Input.Key.Up) { RoutedEvent = System.Windows.Input.Keyboard.KeyDownEvent });
            Pump();
            Check(help.ActualHeight > height && scroll.ScrollableHeight > 0, "help can be resized in the application without losing property scrolling");
            window.Height = 500; Pump();
            Check(view.ActualHeight <= tabs.ActualHeight && scroll.ScrollableHeight > 0, "calculator viewport follows window resizing");
        }
        finally
        {
            window.Close();
            foreach (var calculator in model.RootItems.OfType<CalculatorViewModel>()) calculator.OnDocumentItemDetached();
            if (oldTemplate is null) resources.Remove(templateKey); else resources[templateKey] = oldTemplate;
        }
    }
}
