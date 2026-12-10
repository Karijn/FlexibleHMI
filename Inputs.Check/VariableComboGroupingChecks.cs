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
            var selectors = Descendants(generatorView).OfType<PropertyValueSelector>().ToArray();
            Check(selectors.Length == 6, "generator exposes six typed input selectors");
            var numeric = selectors.Where(item => item.Kind == VariabeleValueKind.Number).ToArray();
            var boolean = selectors.Where(item => item.Kind == VariabeleValueKind.Boolean).ToArray();
            Check(numeric.Length == 4 && boolean.Length == 2 && selectors.All(item => ReferenceEquals(item.Variables, variables)), "generator selectors use the correct kinds and variable store");
            string Name(object item) => (string)item.GetType().GetProperty("Name")!.GetValue(item)!;
            ComboBox Source(PropertyValueSelector item) => (ComboBox)item.FindName("SourceSelector");
            Check(numeric.All(item => Source(item).Items.Cast<object>().Any(option => Name(option) == "Pump_Speed") && !Source(item).Items.Cast<object>().Any(option => Name(option) == "wrong_type")), "numeric inputs filter property choices");
            Check(boolean.All(item => Source(item).Items.Cast<object>().Any(option => Name(option) == "wrong_type") && !Source(item).Items.Cast<object>().Any(option => Name(option) == "Pump_Speed")), "Boolean inputs filter property choices");
            Check(selectors.All(item => Source(item).Items.Groups is not null), "generator input selectors expose groups");
            var outputCombo = Descendants(generatorView).OfType<ComboBox>().Single(combo => combo.IsEditable && VariableGrouping.GetSource(combo) is not null);
            outputCombo.Text = "NewOutput"; Pump();
            Check(generator.Outputs[0].PropertyName == "NewOutput", "output destination remains editable");
            var frequency = numeric.Single(item => item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)!.ParentBinding.Path.Path == "FrequencyPropertyName");
            var literalEditor = (TextBox)frequency.FindName("LiteralEditor");
            literalEditor.Focus(); literalEditor.Text = 2.5.ToString(System.Globalization.CultureInfo.CurrentCulture);
            outputCombo.Focus(); Pump();
            Check(generator.Outputs[0].Frequency == 2.5, "direct numeric text updates generator on focus loss");
            var frequencySource = Source(frequency);
            frequencySource.SelectedItem = frequencySource.Items.Cast<object>().Single(option => Name(option) == "Pump_Device.Level"); Pump();
            Check(generator.Outputs[0].FrequencyPropertyName == "Pump_Device.Level" && generator.Outputs[0].Frequency == 2.5, "field selection retains the direct value");
            variables.Remove("Pump_Device"); Pump();
            Check(!frequency.IsValid && generator.Outputs[0].FrequencyPropertyName == "Pump_Device.Level", "unavailable selection is retained and reported");
            variables.Set("Pump_Device", new StructValue("Device", new Dictionary<string, object?> { ["Level"] = 2d })); Pump();
            Check(frequency.IsValid, "restored field becomes available");
            var saved = generator.SaveDocumentData();
            var restored = new FunctionGenerator.UI.FunctionGeneratorViewModel(variables); restored.LoadDocumentData(saved);
            Check(restored.Outputs[0].FrequencyPropertyName == "Pump_Device.Level" && restored.Outputs[0].Frequency == 2.5, "source and direct value survive save and load");
            frequencySource.SelectedItem = frequencySource.Items.Cast<object>().Single(option => Name(option) == ""); Pump();
            Check(generator.Outputs[0].FrequencyPropertyName == "" && generator.Outputs[0].Frequency == 2.5, "switching to direct restores the value");
            var interval = numeric.Single(item => item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)!.ParentBinding.Path.Path == "UpdateIntervalPropertyName");
            var intervalEditor = Descendants(generatorView).OfType<TextBox>().Single(item => item.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "UpdateIntervalMilliseconds");
            Check(intervalEditor.Visibility == Visibility.Visible, "direct interval editor is visible");
            Source(interval).SelectedItem = Source(interval).Items.Cast<object>().Single(option => Name(option) == "Pump_Device.Level"); Pump();
            Check(intervalEditor.Visibility == Visibility.Collapsed && generator.Outputs[0].UpdateIntervalPropertyName == "Pump_Device.Level" && generator.Outputs[0].UpdateIntervalMilliseconds == 50, "interval source retains and hides direct value");
            Source(interval).SelectedItem = Source(interval).Items.Cast<object>().Single(option => Name(option) == ""); Pump();
            Check(intervalEditor.Visibility == Visibility.Visible && generator.Outputs[0].UpdateIntervalMilliseconds == 50, "direct interval is restored");
            var global = boolean.Single(item => item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)!.ParentBinding.Path.Path == "StartStopPropertyName");
            variables.Set("wrong_type", false);
            Source(global).SelectedItem = Source(global).Items.Cast<object>().Single(option => Name(option) == "wrong_type"); Pump();
            Check(generator.StartStopPropertyName == "wrong_type" && !generator.Outputs[0].IsRunning, "Boolean selection controls the generator");
            variables.Set("wrong_type", true); Pump();
            Check(generator.Outputs[0].IsRunning, "Boolean source starts output");
            variables.Set("wrong_type", false); Pump();
            Check(!generator.Outputs[0].IsRunning, "Boolean source stops output");
            var running = boolean.Single(item => item.GetBindingExpression(PropertyValueSelector.PropertyNameProperty)!.ParentBinding.Path.Path == "RunningPropertyName");
            Source(running).SelectedItem = Source(running).Items.Cast<object>().Single(option => Name(option) == "wrong_type"); Pump();
            Check(generator.Outputs[0].RunningPropertyName == "wrong_type", "per-output Boolean selection updates generator");
        }
        finally { generator.OnDocumentItemDetached(); generatorWindow.Close(); }
    }
}
