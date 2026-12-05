using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ButtonsControl;
using CheckListControl;
using Controls.UI;
using RadioButtonControl;
using VariabeleManager;

internal static class StateTextColorChecks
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
    private static bool IsColor(Brush brush, Color color) => brush is SolidColorBrush solid && solid.Color == color;
    private static JsonElement Legacy(JsonElement document, string? collection)
    {
        var root = JsonNode.Parse(document.GetRawText())!.AsObject();
        IEnumerable<JsonObject> targets = collection is null ? [root] : root[collection]!.AsArray().Select(node => node!.AsObject());
        foreach (var target in targets)
        {
            target.Remove("UseStateTextColors"); target.Remove("SelectedTextColor"); target.Remove("UnselectedTextColor");
        }
        return JsonSerializer.SerializeToElement(root);
    }

    public static void Run()
    {
        var vars = new VariableHandler();
        var selected = new LinearGradientBrush(Colors.Red, Colors.Blue, 0); selected.Freeze();
        vars.Set("SelectedPaint", selected); vars.Set("UnselectedPaint", System.Drawing.Color.Green);
        var buttons = new ButtonsViewModel(vars); var radio = new RadioListViewModel(vars); var list = new CheckListViewModel(vars);
        buttons.OnDocumentItemReattached(); radio.OnDocumentItemReattached(); list.OnDocumentItemReattached();
        var channel = buttons.Channels[0]; var item = list.Items[0];
        var buttonPanel = new ButtonsPanel { DataContext = buttons }; var radioPanel = new RadioListPanel { DataContext = radio }; var checkPanel = new CheckListPanel { DataContext = list };
        var buttonDetails = new ButtonsDetails { DataContext = buttons }; var radioDetails = new RadioListDetails { DataContext = radio }; var checkDetails = new CheckListDetails { DataContext = list };
        var root = new StackPanel();
        foreach (var view in new UserControl[] { buttonPanel, radioPanel, checkPanel, buttonDetails, radioDetails, checkDetails }) root.Children.Add(view);
        var window = new Window { Content = new ScrollViewer { Content = root }, Width = 1000, Height = 1000, ShowInTaskbar = false }; window.Show();
        try
        {
            Pump();
            var button = Descendants(buttonPanel).OfType<Button>().Single();
            var buttonLabel = Descendants(button).OfType<TextBlock>().Single(t => t.Text == channel.Name.Effective);
            var radioToggles = Descendants(radioPanel).OfType<RadioItemToggle>().ToArray();
            var check = Descendants(checkPanel).OfType<CheckItemToggle>().Single();
            var radioLabel = (TextBlock)radioToggles[0].Content; var otherLabel = (TextBlock)radioToggles[1].Content; var checkLabel = (TextBlock)check.Content;
            Check(ReferenceEquals(buttonLabel.Foreground, button.Foreground) && IsColor(radioLabel.Foreground, Colors.Black) && IsColor(checkLabel.Foreground, Colors.Black), "original label appearance is default");
            var legacyButtons = Legacy(buttons.SaveDocumentData(), "Channels");
            var legacyRadio = Legacy(radio.SaveDocumentData(), null);
            var legacyCheck = Legacy(list.SaveDocumentData(), "Items");
            foreach (var source in new[] { channel.SelectedTextColor, radio.SelectedTextColor, item.SelectedTextColor }) source.PropertyName = "SelectedPaint";
            foreach (var source in new[] { channel.UnselectedTextColor, radio.UnselectedTextColor, item.UnselectedTextColor }) source.PropertyName = "UnselectedPaint";
            int dirty = 0; buttons.DocumentDataChanged += (_, _) => dirty++;
            channel.UseStateTextColors = true; radio.UseStateTextColors = true; item.UseStateTextColors = true; Pump();
            Check(dirty > 0 && IsColor(buttonLabel.Foreground, Colors.Green) && ReferenceEquals(radioLabel.Foreground, selected) && IsColor(otherLabel.Foreground, Colors.Green) && IsColor(checkLabel.Foreground, Colors.Green), "initial selected and unselected label paints");
            foreach (var details in new UserControl[] { buttonDetails, radioDetails, checkDetails })
            {
                var selectors = Descendants(details).OfType<PropertyValueSelector>().Where(s => s.PropertyName is "SelectedPaint" or "UnselectedPaint").ToArray();
                Check(selectors.Length == 2 && selectors.All(s => s.Kind == VariabeleValueKind.ColorOrBrush && s.IsValid && s.IsEnabled), "both enabled text color selectors accept variables");
            }
            channel.StateCount.Text = "3"; channel.PressCommand.Execute(null); item.ToggleCommand.Execute(null); radio.Items[1].SelectCommand.Execute(null); Pump();
            Check(ReferenceEquals(buttonLabel.Foreground, selected) && ReferenceEquals(checkLabel.Foreground, selected) && IsColor(radioLabel.Foreground, Colors.Green) && ReferenceEquals(otherLabel.Foreground, selected), "state changes switch labels");
            channel.PressCommand.Execute(null); Pump();
            Check(channel.EffectiveState == 2 && ReferenceEquals(buttonLabel.Foreground, selected), "button state two remains selected");
            var replacement = new RadialGradientBrush(Colors.Purple, Colors.Yellow); replacement.Freeze();
            Task.Run(() => vars.Set("SelectedPaint", replacement)).GetAwaiter().GetResult(); Pump();
            Check(ReferenceEquals(buttonLabel.Foreground, replacement) && ReferenceEquals(checkLabel.Foreground, replacement) && ReferenceEquals(otherLabel.Foreground, replacement), "live brush updates propagate");
            vars.Remove("SelectedPaint"); Pump();
            Check(IsColor(buttonLabel.Foreground, Colors.Black) && IsColor(checkLabel.Foreground, Colors.Black) && IsColor(otherLabel.Foreground, Colors.Black) && channel.SelectedTextColor.Status.Length > 0 && item.SelectedTextColor.Status.Length > 0 && radio.SelectedTextColor.Status.Length > 0, "missing binding reports fallback");
            vars.Set("SelectedPaint", selected); Pump();
            Check(buttons.GetPropertyReferences().Any(r => r.PropertyName == "SelectedPaint") && radio.GetPropertyReferences().Any(r => r.PropertyName == "UnselectedPaint") && list.GetPropertyReferences().Any(r => r.PropertyName == "SelectedPaint"), "text color usages reported");
            var buttonCopy = (ButtonsViewModel)buttons.Copy(); var radioCopy = (RadioListViewModel)radio.Copy(); var checkCopy = (CheckListViewModel)list.Copy();
            Check(buttonCopy.Channels[0].UseStateTextColors && buttonCopy.Channels[0].SelectedTextColor.PropertyName == "SelectedPaint" && radioCopy.UseStateTextColors && radioCopy.UnselectedTextColor.PropertyName == "UnselectedPaint" && checkCopy.Items[0].UseStateTextColors && checkCopy.Items[0].SelectedTextColor.PropertyName == "SelectedPaint", "settings survive copy and document load");
            foreach (var source in new[] { channel.SelectedTextColor, radio.SelectedTextColor, item.SelectedTextColor }) { source.PropertyName = ""; source.Text = "Orange"; }
            Pump();
            Check(IsColor(buttonLabel.Foreground, Colors.Orange) && IsColor(checkLabel.Foreground, Colors.Orange) && IsColor(otherLabel.Foreground, Colors.Orange), "direct selected colors render");
            channel.UseStateTextColors = false; radio.UseStateTextColors = false; item.UseStateTextColors = false; Pump();
            Check(ReferenceEquals(buttonLabel.Foreground, button.Foreground) && IsColor(checkLabel.Foreground, Colors.Black) && IsColor(otherLabel.Foreground, Colors.Black), "disabling state colors restores prior behavior");
            buttons.LoadDocumentData(legacyButtons); radio.LoadDocumentData(legacyRadio); list.LoadDocumentData(legacyCheck); Pump();
            Check(!buttons.Channels[0].UseStateTextColors && !radio.UseStateTextColors && !list.Items[0].UseStateTextColors && radio.SelectedTextColor.PropertyName == "", "old documents restore legacy behavior and clear prior settings");
            var restoredButton = Descendants(buttonPanel).OfType<Button>().Single();
            var restoredLabel = Descendants(restoredButton).OfType<TextBlock>().Single(t => t.Text == buttons.Channels[0].Name.Effective);
            Check(ReferenceEquals(restoredLabel.Foreground, restoredButton.Foreground) && IsColor(((TextBlock)Descendants(radioPanel).OfType<RadioItemToggle>().First().Content).Foreground, Colors.Black) && IsColor(((TextBlock)Descendants(checkPanel).OfType<CheckItemToggle>().Single().Content).Foreground, Colors.Black), "legacy documents render original labels");
        }
        finally { buttons.OnDocumentItemDetached(); radio.OnDocumentItemDetached(); list.OnDocumentItemDetached(); window.Close(); }
    }
}
