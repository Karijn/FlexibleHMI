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
using PropertyManager;
using PropertyManager.Interfaces;
using PropertyManager.UI;
using VUMeter.UI;

internal static class PropertyUsageChecks
{
    private sealed class Node(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => -1;
        public override string ChildRule => "Children";
        public override TreeItemNode Copy() => Copy(new Node(kind));
    }

    public class SettingsFake : GridDragChecks.Fake<IUserSettingsService>
    {
        private bool _leftExpanded;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == "get_IsLeftPanelExpanded") return _leftExpanded;
            if (method.Name == "set_IsLeftPanelExpanded") { _leftExpanded = (bool)args![0]!; return null; }
            return base.Invoke(method, args);
        }
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("Temperature", 1d);
        variables.Set("temperature", 2d);
        variables.Set("pi", 3d);
        variables.Set("Position", new StructValue("Point", new Dictionary<string, object?> { ["X"] = 1d }));
        variables.Set("Position.X", 4d);
        variables.Set("Samples", new ArrayValue("Double", new object?[] { 1d }));
        var registry = new StructTypeRegistry(variables);
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        var registrations = new ServiceCollection();
        foreach (var kind in kinds)
            registrations.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Node((string)key!));
        using var creatorsProvider = registrations.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), creatorsProvider));
        var settings = DispatchProxy.Create<IUserSettingsService, SettingsFake>();
        var main = new MainWindowViewModel(
            DispatchProxy.Create<IConfirmationService, GridDragChecks.Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, GridDragChecks.Fake<IThemeService>>(),
            DispatchProxy.Create<ITreeDocumentService, GridDragChecks.Fake<ITreeDocumentService>>(),
            DispatchProxy.Create<ITreeDocumentProperties, GridDragChecks.Fake<ITreeDocumentProperties>>(),
            settings, creators);
        using var provider = new ServiceCollection().AddSingleton(main).BuildServiceProvider();
        var search = new PropertyUsageSearch(provider);
        var managerServices = new ServiceCollection();
        new PropertyManager.UI.AddinRegistrator().RegisterAddIn(managerServices);
        managerServices.AddSingleton<IPropertyUsageSearch>(search);
        using var managerProvider = managerServices.BuildServiceProvider();
        var registeredEditor = (PropertyManagerViewModel)managerProvider.GetRequiredKeyedService<TreeItemNode>("propertymanager");
        registeredEditor.FindPropertyUsagesCommand.Execute(null);
        Check(registeredEditor.UsageStatus.Contains("Select"), "registered editor resolves with search");
        registeredEditor.OnDocumentItemDetached();
        var parent = new Node("parent") { Name = "Panel" };
        var calculator = new CalculatorViewModel(variables, registry) { Name = "Calc" };
        calculator.Calculations[0].Expression = "Temperature + temperature + Position.X + Samples[0] + max(Temperature, 1e2) + pi + {pi} + 'Temperature'";
        calculator.Calculations[0].OutputPropertyName = "Temperature";
        parent.Children.Add(calculator);
        main.RootItems.Add(parent);
        var usages = search.FindUsages("Temperature");
        Check(usages.Count == 2 && usages.All(item => item.ItemPath == "Panel / Calc"), "nested path and separate output/expression usages");
        Check(search.FindUsages("temperature").Count == 1 && search.FindUsages("TEMPERATURE").Count == 0, "case-sensitive matching");
        Check(search.FindUsages("Position").Count == 0 && search.FindUsages("Position.X").Count == 1, "exact property shadows struct path");
        Check(search.FindUsages("Samples").Count == 1 && search.FindUsages("pi").Count == 1, "array path and braced constant name");
        variables.Remove("Position.X");
        Check(search.FindUsages("Position").Count == 1, "struct root after exact property removal");
        var fieldInputType = typeof(Inputs.UI.Potmeter.PotentiometerView).Assembly.GetType("Inputs.UI.Potmeter.PotentiometerViewModel", true)!;
        var fieldInput = (TreeItemNode)Activator.CreateInstance(fieldInputType, variables)!;
        fieldInputType.GetProperty("PropertyName")!.SetValue(fieldInput, "Position.X");
        parent.Children.Add(fieldInput);
        Check(search.FindUsages("Position").Any(item => ReferenceEquals(item.Item, fieldInput)), "struct-root search includes field bindings");
        variables.Set("Position.X", 4d);
        Check(!search.FindUsages("Position").Any(item => ReferenceEquals(item.Item, fieldInput)) && search.FindUsages("Position.X").Any(item => ReferenceEquals(item.Item, fieldInput)), "struct-root search respects exact-name shadowing");
        variables.Remove("Position.X");
        parent.Children.Remove(fieldInput);
        calculator.Calculations[0].Expression = "'Temperature' + \"temperature\" + 1e2";
        Check(search.FindUsages("Temperature").Count == 1 && search.FindUsages("temperature").Count == 0, "refresh and ignored literals");

        var editor = new PropertyManagerViewModel(variables, registry, search);
        editor.FindPropertyUsagesCommand.Execute(null);
        Check(editor.UsageStatus.Contains("Select"), "selection required");
        editor.SelectedProperty = editor.Properties.Single(item => item.Name == "Temperature");
        editor.FindPropertyUsagesCommand.Execute(null);
        Check(editor.PropertyUsages.Count == 1, "editor displays search results");
        editor.SelectedProperty = editor.Properties.Single(item => item.Name == "temperature");
        Check(editor.PropertyUsages.Count == 0 && editor.UsageStatus == "", "selection clears results");
        editor.FindPropertyUsagesCommand.Execute(null);
        Check(editor.UsageStatus.StartsWith("No usages found.") && editor.UsageStatus.Contains("participating add-ins"), "empty search status and add-in limitation");
        var copiedEditor = (PropertyManagerViewModel)editor.Copy();
        copiedEditor.SelectedProperty = copiedEditor.Properties.Single(item => item.Name == "Temperature");
        copiedEditor.FindPropertyUsagesCommand.Execute(null);
        Check(copiedEditor.PropertyUsages.Count == 1, "copied editor retains search");
        copiedEditor.OnDocumentItemDetached();

        var ledType = typeof(XYPlot).Assembly.GetType("VUMeter.UI.LedBarViewModel", true)!;
        var led = (TreeItemNode)Activator.CreateInstance(ledType, variables)!;
        ledType.GetProperty("ColumnCount")!.SetValue(led, 2);
        ledType.GetProperty("SelectedColumn")!.SetValue(led, 2);
        ledType.GetProperty("PropertyName")!.SetValue(led, "Temperature");
        ledType.GetProperty("ColumnCount")!.SetValue(led, 1);
        Check(((IPropertyUsageProvider)led).GetPropertyReferences().Any(item => item.Location == "Column 2" && item.PropertyName == "Temperature"), "persisted hidden LED column");
        var scopeType = typeof(XYPlot).Assembly.GetType("VUMeter.UI.OscilloscopeViewModel", true)!;
        var scope = (TreeItemNode)Activator.CreateInstance(scopeType, variables)!;
        scopeType.GetProperty("TriggerSource")!.SetValue(scope, "Temperature");
        Check(((IPropertyUsageProvider)scope).GetPropertyReferences().Any(item => item.Location == "Trigger source" && item.PropertyName == "Temperature"), "oscilloscope trigger source");
        var meterType = typeof(XYPlot).Assembly.GetType("VUMeter.UI.VUMeterViewModel", true)!;
        var meter = Activator.CreateInstance(meterType, variables)!;
        meterType.GetProperty("ShowLegendProperty")!.SetValue(meter, "Temperature");
        Check(((IPropertyUsageProvider)meter).GetPropertyReferences().Any(item => item.Location == "Legend visibility" && item.PropertyName == "Temperature"), "meter binding");
        var plotType = typeof(XYPlot).Assembly.GetType("VUMeter.UI.XYControlViewModel", true)!;
        var plot = Activator.CreateInstance(plotType, variables)!;
        var points = (System.Collections.IList)plotType.GetProperty("Points")!.GetValue(plot)!;
        points[0]!.GetType().GetProperty("XProperty")!.SetValue(points[0], "Temperature");
        Check(((IPropertyUsageProvider)plot).GetPropertyReferences().Any(item => item.Location == "Point 1 X" && item.PropertyName == "Temperature"), "plot point binding");
        var inputType = typeof(Inputs.UI.Potmeter.PotentiometerView).Assembly.GetType("Inputs.UI.Potmeter.PotentiometerViewModel", true)!;
        var input = Activator.CreateInstance(inputType, variables)!;
        inputType.GetProperty("PropertyName")!.SetValue(input, "Temperature");
        Check(((IPropertyUsageProvider)input).GetPropertyReferences().Any(item => item.PropertyName == "Temperature"), "input binding");
        CheckNavigation(main, settings, editor, parent, calculator, variables, registry);
        ((IDocumentItemDetached)calculator).OnDocumentItemDetached();
        editor.OnDocumentItemDetached();
    }

    private static void CheckNavigation(MainWindowViewModel main, IUserSettingsService settings, PropertyManagerViewModel editor,
        TreeItemNode parent, CalculatorViewModel calculator, VariableHandler variables, StructTypeRegistry registry)
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var duplicate = new CalculatorViewModel(variables, registry) { Name = "Calc" };
        duplicate.Calculations[0].OutputPropertyName = "Temperature";
        parent.Children.Add(duplicate);
        var manager = new CalculatorViewModel(variables, registry) { Name = "Manager" };
        manager.Calculations[0].OutputPropertyName = "Temperature";
        main.RootItems.Add(manager);
        editor.SelectedProperty = editor.Properties.Single(item => item.Name == "Temperature");
        editor.FindPropertyUsagesCommand.Execute(null);

        var selector = new ViewTemplateSelector(ViewKind.MainView, [], new DataTemplate());
        var window = new MainWindow(main, settings, selector, selector) { Width = 900, Height = 700, ShowInTaskbar = false };
        var editorView = new PropertyManagerView { DataContext = editor };
        var editorWindow = new Window { Content = editorView, Width = 900, Height = 600, ShowInTaskbar = false };
        window.Show();
        editorWindow.Show();
        Pump();
        var list = (ListView)editorView.FindName("PropertyUsagesList");
        var tree = (TreeView)window.FindName("ItemTree");
        var first = editor.PropertyUsages.Single(item => ReferenceEquals(item.Item, calculator));
        var second = editor.PropertyUsages.Single(item => ReferenceEquals(item.Item, duplicate));
        Check(first.ItemPath == second.ItemPath, "duplicate paths tested");
        list.SelectedItem = second;
        Pump();
        Check(main.IsLeftExpanded && parent.IsExpanded && ReferenceEquals(main.SelectedTreeItem, duplicate) && ReferenceEquals(tree.SelectedItem, duplicate), "usage selection opens tree and selects exact nested item");
        list.SelectedItem = first;
        Pump();
        Check(ReferenceEquals(tree.SelectedItem, calculator), "duplicate path selects the correct item");
        list.SelectedItem = editor.PropertyUsages.Single(item => ReferenceEquals(item.Item, manager));
        Pump();
        var managerContainer = (TreeViewItem)tree.ItemContainerGenerator.ContainerFromItem(manager);
        Check(ReferenceEquals(tree.SelectedItem, manager) && managerContainer.Visibility == Visibility.Visible, "hidden manager is visible and selected");
        main.SelectAndRevealTreeItem(calculator);
        Pump();
        Check(ReferenceEquals(tree.SelectedItem, calculator) && managerContainer.Visibility == Visibility.Collapsed, "manager hides again after selecting another item");
        var selectedRow = (ListViewItem)list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem);
        selectedRow.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
            { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseDownEvent });
        Pump();
        Check(ReferenceEquals(tree.SelectedItem, manager), "clicking an already-selected usage navigates again");
        main.IsLeftExpanded = false;
        Pump();
        selectedRow.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
            { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseDownEvent });
        Pump();
        Check(main.IsLeftExpanded && ReferenceEquals(tree.SelectedItem, manager), "repeated navigation reopens collapsed tree");
        parent.Children.Remove(duplicate);
        list.SelectedItem = second;
        Pump();
        Check(ReferenceEquals(main.SelectedTreeItem, manager) && editor.UsageStatus.Contains("no longer"), "stale result reports removal without changing tree selection");
        list.SelectedItem = first;
        Pump();
        Check(ReferenceEquals(tree.SelectedItem, calculator) && !editor.UsageStatus.Contains("no longer"), "successful navigation clears stale-result status");
        editorWindow.Close();
        window.Close();
        duplicate.OnDocumentItemDetached();
        manager.OnDocumentItemDetached();
    }
}
