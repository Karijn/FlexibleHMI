using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class VariableComboGroupingChecks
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
    private static string Label(CollectionViewGroup group) => (string)group.Name.GetType().GetProperty("Label")!.GetValue(group.Name)!;
    private static CollectionViewGroup Group(ComboBox combo, string prefix) => combo.Items.Groups.Cast<CollectionViewGroup>().Single(group => Equals(group.Name.GetType().GetProperty("Prefix")!.GetValue(group.Name), prefix));
    private sealed class Model : INotifyPropertyChanged
    {
        public ObservableCollection<string> Names { get; } = ["Pump_Speed", "Pump_State", "Plain", "Ungrouped_Value", "pump_State", "A_B_C"];
        private string _value = "Pump_Speed";
        public string Value { get => _value; set { if (_value != value) { _value = value; PropertyChanged?.Invoke(this, new(nameof(Value))); } } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }
    public static void Run()
    {
        var model = new Model();
        var first = new ComboBox { IsEditable = true, DataContext = model };
        first.SetBinding(VariableGrouping.SourceProperty, new Binding(nameof(Model.Names)));
        first.SetBinding(ComboBox.TextProperty, new Binding(nameof(Model.Value)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        var second = new ComboBox { IsEditable = true, DataContext = model };
        second.SetBinding(VariableGrouping.SourceProperty, new Binding(nameof(Model.Names)));
        var variables = new VariableHandler();
        variables.Set("Pump_Speed", 3); variables.Set("Pump_State", 4); variables.Set("pump_State", 5); variables.Set("Plain", 6); variables.Set("wrong_type", true);
        variables.Set("Pump_Device", new StructValue("Device", new Dictionary<string, object?> { ["Level"] = 2d }));
        var selector = new PropertyValueSelector { Variables = variables, PropertyName = "Pump_Speed", LiteralValue = "12" };
        var window = new Window { Content = new StackPanel { Children = { first, second, selector } }, Width = 600, Height = 400, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            Check(Group(first, "Pump").Items.Cast<string>().SequenceEqual(new[] { "Pump_Speed", "Pump_State" }), "group contains complete names");
            Check(Label(Group(first, "")) == "Ungrouped" && Label(Group(first, "Ungrouped")) == "Ungrouped", "ungrouped and similarly named group remain distinct");
            Check(Group(first, "pump").ItemCount == 1 && Group(first, "A_B").ItemCount == 1, "case and multiple separators preserved");
            Check(first.Text == "Pump_Speed", "initial editable binding preserved");
            first.SelectedItem = "Pump_State"; Pump(); Check(model.Value == "Pump_State", "selection writes full name");
            first.Text = "Custom_Name"; Pump(); Check(model.Value == "Custom_Name", "custom input remains editable");
            model.Names.Add("New_Value"); Pump(); Check(Group(first, "New").ItemCount == 1 && Group(second, "New").ItemCount == 1 && model.Value == "Custom_Name", "shared source updates independently without losing custom text");
            var replacement = new ComboBox { IsEditable = true, DataContext = model };
            replacement.SetBinding(ComboBox.TextProperty, new Binding(nameof(Model.Value)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            VariableGrouping.SetSource(replacement, model.Names);
            VariableGrouping.SetSource(replacement, new[] { "Pump_Speed", "New_Value" }); Pump();
            Check(replacement.Text == "Custom_Name" && model.Value == "Custom_Name", "replacing source retains custom text");
            replacement.SelectedItem = "Pump_Speed"; Pump();
            VariableGrouping.SetSource(replacement, new[] { "Pump_Speed", "Other_Value" }); Pump();
            Check(replacement.Text == "Pump_Speed" && model.Value == "Pump_Speed", "replacing source retains an existing selected value");
            first.IsDropDownOpen = true; Pump();
            var popup = (System.Windows.Controls.Primitives.Popup)first.Template.FindName("PART_Popup", first);
            var texts = Descendants(popup.Child).OfType<TextBlock>().Select(item => item.Text).ToArray();
            Check(texts.Contains("Pump") && texts.Contains("Speed") && texts.Contains("Plain") && texts.Contains("C") && !texts.Contains("Pump_Speed"), "dropdown shows group headings and name suffixes");
            first.IsDropDownOpen = false;

            var source = (ComboBox)selector.FindName("SourceSelector");
            string Name(object item) => (string)item.GetType().GetProperty("Name")!.GetValue(item)!;
            Check(Group(source, "Pump").Items.Cast<object>().Any(item => Name(item) == "Pump_Device.Level"), "struct field grouped and retains full path");
            Check(!source.Items.Cast<object>().Any(item => Name(item) == "wrong_type"), "type filtering unchanged");
            source.IsDropDownOpen = true; Pump();
            var sourcePopup = (System.Windows.Controls.Primitives.Popup)source.Template.FindName("PART_Popup", source);
            var sourceTexts = Descendants(sourcePopup.Child).OfType<TextBlock>().Select(item => item.Text).ToArray();
            Check(sourceTexts.Contains("Variabele: Speed") && sourceTexts.Contains("Variabele: Device.Level") && sourceTexts.Contains("Direct value") && !sourceTexts.Contains("Variabele: Pump_Speed"), "source dropdown shows suffixes and direct value");
            source.IsDropDownOpen = false;
            source.SelectedItem = source.Items.Cast<object>().Single(item => Name(item) == "pump_State"); Pump();
            Check(selector.PropertyName == "pump_State", "identical suffixes in separate groups select the correct full name");
            source.SelectedItem = source.Items.Cast<object>().Single(item => Name(item) == "Pump_State"); Pump();
            Check(selector.PropertyName == "Pump_State" && selector.LiteralValue == "12", "selecting grouped property retains literal");
            Check(Descendants(source).OfType<TextBlock>().Any(item => item.Text == "Variabele: Pump_State"), "closed selector shows the full selected name");
            variables.Remove("Pump_State"); Pump();
            Check(selector.PropertyName == "Pump_State" && !selector.IsValid && Group(source, "Pump").Items.Cast<object>().Any(item => Name(item) == "Pump_State"), "unavailable selection retained in its group");
            source.IsDropDownOpen = true; Pump();
            Check(Descendants(sourcePopup.Child).OfType<TextBlock>().Any(item => item.Text == "Unavailable property: State"), "unavailable option shows its status and suffix");
            source.IsDropDownOpen = false;
            variables.Set("Pump_State", 9); Pump(); Check(selector.IsValid && selector.PropertyName == "Pump_State", "restored property remains selected");
            source.SelectedItem = source.Items.Cast<object>().Single(item => Name(item) == ""); Pump();
            Check(string.IsNullOrEmpty(selector.PropertyName) && selector.LiteralValue == "12", "direct value remains selectable");
        }
        finally { window.Close(); }

        var generator = new FunctionGenerator.UI.FunctionGeneratorViewModel(variables);
        generator.OnDocumentItemReattached();
        var generatorView = new FunctionGenerator.UI.FunctionGeneratorView { DataContext = generator };
        var generatorWindow = new Window { Content = generatorView, Width = 1000, Height = 750, ShowInTaskbar = false };
        generatorWindow.Show();
        try
        {
            Pump();
            var combos = Descendants(generatorView).OfType<ComboBox>().Where(combo => VariableGrouping.GetSource(combo) is not null).ToArray();
            Check(combos.Length == 7, "generator variable selectors use grouping");
            Check(combos.Count(combo => combo.Items.Cast<object>().Contains("Pump_Speed")) == 5, "generator numeric selectors retain their filter");
            Check(combos.Count(combo => combo.Items.Cast<object>().Contains("wrong_type")) == 2, "generator Boolean selectors retain their filter");
            Check(combos.All(combo => combo.Items.Groups is not null), "generator selectors expose groups");
        }
        finally { generator.OnDocumentItemDetached(); generatorWindow.Close(); }
    }
}
