using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ButtonsControl;
using CheckListControl;
using Controls.UI;
using RadioButtonControl;
using VariabeleManager;
using VariabeleManager.UI;

internal static class ChoiceControlBrushChecks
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
        var gradient = new LinearGradientBrush(Colors.Red, Colors.Blue, 0); gradient.Freeze();
        var radial = new RadialGradientBrush(Colors.Green, Colors.Yellow); radial.Freeze();
        variables.Set("Paint", gradient); variables.Set("Second", radial);
        var buttons = new ButtonsViewModel(variables);
        var radio = new RadioListViewModel(variables);
        var list = new CheckListViewModel(variables);
        buttons.OnDocumentItemReattached(); radio.OnDocumentItemReattached(); list.OnDocumentItemReattached();
        var channel = buttons.Channels[0];
        channel.Color.PropertyName = "Paint"; channel.States[0].Color.PropertyName = "Second";
        radio.LabelColor.PropertyName = "Paint"; radio.CheckedColor.PropertyName = "Second"; radio.UncheckedColor.PropertyName = "Paint";
        var item = list.Items[0];
        item.Color.PropertyName = "Paint"; item.CheckedColor.PropertyName = "Second"; item.UncheckedColor.PropertyName = "Paint";
        var buttonPanel = new ButtonsPanel { DataContext = buttons };
        var radioPanel = new RadioListPanel { DataContext = radio };
        var checkPanel = new CheckListPanel { DataContext = list };
        var buttonDetails = new ButtonsDetails { DataContext = buttons };
        var radioDetails = new RadioListDetails { DataContext = radio };
        var checkDetails = new CheckListDetails { DataContext = list };
        var root = new StackPanel();
        foreach (var control in new UserControl[] { buttonPanel, radioPanel, checkPanel, buttonDetails, radioDetails, checkDetails }) root.Children.Add(control);
        var window = new Window { Content = new ScrollViewer { Content = root }, Width = 1000, Height = 1000, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            foreach (var (details, expected) in new (UserControl, int)[] { (buttonDetails, 2), (radioDetails, 3), (checkDetails, 3) })
            {
                var selectors = Descendants(details).OfType<PropertyValueSelector>().Where(s => s.Kind == VariabeleValueKind.ColorOrBrush && s.PropertyName is "Paint" or "Second").ToArray();
                Check(selectors.Length == expected && selectors.All(s => s.IsValid && ((ComboBox)s.FindName("SourceSelector")).Items.Cast<object>().Any(o => o.ToString()!.Contains(s.PropertyName!))), "brush selectors list each bound variable");
            }
            var button = Descendants(buttonPanel).OfType<Button>().Single();
            var led = Descendants(buttonPanel).OfType<Ellipse>().Single();
            var radioToggle = Descendants(radioPanel).OfType<RadioItemToggle>().First();
            var checkToggle = Descendants(checkPanel).OfType<CheckItemToggle>().Single();
            Check(ReferenceEquals(button.Background, gradient) && ReferenceEquals(led.Fill, radial), "button face and state LED use brushes");
            channel.PressCommand.Execute(null); Pump();
            Check(led.Fill is RadialGradientBrush lens && !ReferenceEquals(lens, radial), "direct LED colors retain the lens effect");
            channel.PressCommand.Execute(null); Pump();
            Check(ReferenceEquals(led.Fill, radial), "button state switches back to brush LED");
            Check(ReferenceEquals(((TextBlock)radioToggle.Content).Foreground, gradient) && ReferenceEquals(radioToggle.Foreground, radial), "radio label and selected indicator use brushes");
            Check(ReferenceEquals(((TextBlock)checkToggle.Content).Foreground, gradient) && ReferenceEquals(checkToggle.Foreground, gradient), "check label and unchecked indicator use brushes");
            item.ToggleCommand.Execute(null); Pump();
            Check(ReferenceEquals(checkToggle.Foreground, radial), "checked indicator uses brush");
            list.Items[0].Indicator.Text = "LED"; radio.Indicator.Text = "LED"; Pump();
            Check(ReferenceEquals(((Ellipse)checkToggle.Template.FindName("Led", checkToggle)).Fill, radial), "checked LED uses brush");
            Check(ReferenceEquals(((Ellipse)radioToggle.Template.FindName("Led", radioToggle)).Fill, radial), "selected radio LED uses brush");
            radio.Items[1].SelectCommand.Execute(null); Pump();
            Check(ReferenceEquals(radioToggle.Foreground, gradient) && ReferenceEquals(((Ellipse)radioToggle.Template.FindName("Led", radioToggle)).Fill, gradient), "unselected radio uses brush");
            Task.Run(() => variables.Set("Paint", radial)).GetAwaiter().GetResult(); Pump();
            Check(ReferenceEquals(button.Background, radial) && ReferenceEquals(((TextBlock)checkToggle.Content).Foreground, radial), "worker updates repaint controls");
            variables.Set("Paint", System.Drawing.Color.Coral); Pump();
            Check(button.Background is SolidColorBrush solid && solid.Color == Colors.Coral && ((TextBlock)radioToggle.Content).Foreground is SolidColorBrush label && label.Color == Colors.Coral, "color variables still render");
            variables.Remove("Paint"); Pump();
            Check(channel.Color.Status.Length > 0 && item.Color.Status.Length > 0 && radio.LabelColor.Status.Length > 0 && button.Background is SolidColorBrush, "missing sources fall back with status");
            var foreign = Task.Run(() => new LinearGradientBrush(Colors.Black, Colors.White, 0)).GetAwaiter().GetResult();
            variables.Set("Paint", foreign); Pump();
            Check(channel.Color.Status.Length > 0 && item.Color.Status.Length > 0 && radio.LabelColor.Status.Length > 0, "foreign mutable brush falls back");
            var mutable = new SolidColorBrush(Colors.Black) { Opacity = 0.8 };
            variables.Set("Paint", mutable); Pump();
            Check(button.Background is SolidColorBrush frozen && frozen.IsFrozen && !ReferenceEquals(frozen, mutable) && frozen.Opacity == 0.8 && ReferenceEquals(button.Foreground, Brushes.White), "mutable brush is snapshotted and text contrasts");
            variables.Set("Paint", gradient); Pump();
            var buttonCopy = new ButtonsViewModel(variables); buttonCopy.LoadDocumentData(buttons.SaveDocumentData());
            var radioCopy = new RadioListViewModel(variables); radioCopy.LoadDocumentData(radio.SaveDocumentData());
            var checkCopy = new CheckListViewModel(variables); checkCopy.LoadDocumentData(list.SaveDocumentData());
            Check(buttonCopy.Channels[0].Color.PropertyName == "Paint" && buttonCopy.Channels[0].States[0].Color.PropertyName == "Second" && ReferenceEquals(buttonCopy.Channels[0].Color.EffectivePaint, gradient), "button brush sources persist");
            Check(radioCopy.LabelColor.PropertyName == "Paint" && radioCopy.CheckedColor.PropertyName == "Second" && ReferenceEquals(radioCopy.CheckedColor.EffectivePaint, radial), "radio brush sources persist");
            Check(checkCopy.Items[0].Color.PropertyName == "Paint" && checkCopy.Items[0].CheckedColor.PropertyName == "Second" && ReferenceEquals(checkCopy.Items[0].CheckedColor.EffectivePaint, radial), "check brush sources persist");
            var snapshot = new VariableHandlerDocumentProperties(variables, new StructTypeRegistry(variables)).GetVariabeles();
            var restored = new VariableHandler();
            new VariableHandlerDocumentProperties(restored, new StructTypeRegistry(restored)).LoadVariabeles(snapshot);
            var reopened = new CheckListViewModel(restored); reopened.LoadDocumentData(list.SaveDocumentData());
            Check(reopened.Items[0].Color.EffectivePaint is LinearGradientBrush saved && saved.IsFrozen && saved.GradientStops[0].Color == Colors.Red, "brush variables and bindings restore together");
        }
        finally { buttons.OnDocumentItemDetached(); radio.OnDocumentItemDetached(); list.OnDocumentItemDetached(); window.Close(); }
    }
}
