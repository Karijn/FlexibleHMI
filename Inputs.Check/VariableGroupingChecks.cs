using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using VariabeleManager;
using VariabeleManager.UI;

internal static class VariableGroupingChecks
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
        foreach (var name in new[] { "Pump_Speed", "Pump_State", "Pump_Motor_Speed", "pump_State", "Plain", "_leading", "trailing_", "A__Value" })
            variables.Set(name, 1);
        var model = new VariabeleManagerViewModel(variables, new StructTypeRegistry(variables));
        var view = new VariabeleManagerView { DataContext = model };
        var window = new Window { Content = view, Width = 1000, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var list = (ListView)view.FindName("PropertiesList");
            var grouped = CollectionViewSource.GetDefaultView(list.ItemsSource);
            CollectionViewGroup Group(string name) => grouped.Groups!.Cast<CollectionViewGroup>().Single(group => Equals(group.Name, name));
            string[] Names(string name) => Group(name).Items.Cast<NameValue>().Select(item => item.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
            Check(Names("Pump").SequenceEqual(new[] { "Pump_Speed", "Pump_State" }), "same prefixes share a group");
            Check(Names("Pump_Motor").SequenceEqual(new[] { "Pump_Motor_Speed" }), "multiple separators use the full prefix");
            Check(Names("pump").SequenceEqual(new[] { "pump_State" }), "groups are case-sensitive");
            Check(Names("").SequenceEqual(new[] { "Plain", "_leading", "trailing_" }), "unusable separators remain ungrouped");
            Check(Names("A_").SequenceEqual(new[] { "A__Value" }), "repeated separators preserve the group prefix");
            var pumpExpander = Descendants(list).OfType<Expander>().Single(item => item.DataContext is CollectionViewGroup group && Equals(group.Name, "Pump"));
            Check(pumpExpander.IsExpanded && pumpExpander.Header is TextBlock { Text: "Pump" }, "group is rendered with an expanded header");
            pumpExpander.IsExpanded = false; Pump();
            Check(!pumpExpander.IsExpanded, "group can be collapsed");
            pumpExpander.IsExpanded = true; Pump();

            var speed = model.Properties.Single(item => item.Name == "Pump_Speed");
            var row = Descendants(pumpExpander).OfType<ListViewItem>().Single(item => ReferenceEquals(item.DataContext, speed));
            Check(Descendants(row).OfType<TextBlock>().Any(item => item.Text == "Speed") && !Descendants(row).OfType<TextBlock>().Any(item => item.Text == "Pump_Speed"), "grouped row shows only the suffix");
            Check(model.Properties.Single(item => item.Name == "Plain").DisplayName == "Plain" && model.Properties.Single(item => item.Name == "_leading").DisplayName == "_leading" && model.Properties.Single(item => item.Name == "trailing_").DisplayName == "trailing_" && model.Properties.Single(item => item.Name == "Pump_Motor_Speed").DisplayName == "Speed", "ungrouped and multi-underscore names display correctly");
            var temporary = new NameValue { Name = "Pump_Speed" };
            temporary.Name = "Motor_Power";
            Check(temporary.GroupName == "Motor" && temporary.DisplayName == "Power", "display name follows name changes");
            row.IsSelected = true; Pump();
            Check(ReferenceEquals(model.SelectedProperty, speed) && model.PropertyName == "Pump_Speed", "selecting grouped item edits its full name");
            variables.Set("Pump_Speed", 3); Pump();
            Check(ReferenceEquals(list.SelectedItem, speed) && Equals(speed.Value, 3), "live updates keep the selected row");
            variables.Set("Pump_New", 4); Pump();
            Check(Names("Pump").Contains("Pump_New"), "new variables join existing groups");
            variables.Set("Other_New", 5); Pump();
            Check(Names("Other").SequenceEqual(new[] { "Other_New" }), "new group appears immediately");
            variables.Remove("Other_New"); Pump();
            Check(!grouped.Groups!.Cast<CollectionViewGroup>().Any(group => Equals(group.Name, "Other")), "empty group disappears");

            model.PropertyName = "Motor_Speed"; model.ValueInput = "7";
            model.SavePropertyCommand.Execute(null); Pump();
            Check(variables.TryGet<int>("Motor_Speed", out var value) && value == 7 && !variables.TryGet<int>("Pump_Speed", out _), "renaming saves the full variable name");
            Check(Names("Motor").SequenceEqual(new[] { "Motor_Speed" }) && !Names("Pump").Contains("Pump_Speed"), "rename moves variable between groups");
            var motor = model.Properties.Single(item => item.Name == "Motor_Speed");
            list.SelectedItem = motor; Pump();
            model.DeletePropertyCommand.Execute(null); Pump();
            Check(!variables.TryGet<int>("Motor_Speed", out _) && !grouped.Groups!.Cast<CollectionViewGroup>().Any(group => Equals(group.Name, "Motor")), "delete removes the variable and its empty group");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }
}
