using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FunctionGenerator.UI;
using VariabeleManager;

internal static class FunctionGeneratorDirectRunningChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        var generator = new FunctionGeneratorViewModel(variables);
        generator.OnDocumentItemReattached();
        generator.AddOutputCommand.Execute(null);
        var first = generator.Outputs[0];
        var second = generator.Outputs[1];
        var view = new FunctionGeneratorView { DataContext = generator };
        var window = new Window { Content = view, Width = 1200, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            Check(!Descendants(view).OfType<Button>().Any(item => item.Content is string text && text is "Start" or "Stop" or "Start all outputs" or "Stop all outputs"), "obsolete start and stop buttons are absent");
            var all = Descendants(view).OfType<CheckBox>().Single(item => item.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "AllOutputsRunning");
            var firstCheck = Descendants(view).OfType<CheckBox>().Single(item => ReferenceEquals(item.DataContext, first) && item.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "DirectRunning");
            var secondCheck = Descendants(view).OfType<CheckBox>().Single(item => ReferenceEquals(item.DataContext, second) && item.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "DirectRunning");
            Check(all.Visibility == Visibility.Visible && firstCheck.Visibility == Visibility.Visible && all.IsChecked == false && firstCheck.IsChecked == false, "direct mode initially shows stopped checkboxes");
            Toggle(firstCheck);
            Pump();
            Check(first.IsRunning && !second.IsRunning && all.IsChecked is null, "individual checkbox starts one output and global state is mixed");
            Toggle(all);
            Pump();
            Check(!first.IsRunning && !second.IsRunning && all.IsChecked == false, "toggling mixed global state stops all outputs");
            Toggle(all);
            Pump();
            Check(first.IsRunning && second.IsRunning && all.IsChecked == true && secondCheck.IsChecked == true, "global checkbox starts all outputs");
            Toggle(all);
            Pump();
            Check(!first.IsRunning && !second.IsRunning && firstCheck.IsChecked == false && secondCheck.IsChecked == false, "global checkbox stops all outputs");
            first.PropertyName = "";
            Toggle(firstCheck);
            Pump();
            Check(!first.IsRunning && firstCheck.IsChecked == false && first.Status.Contains("property name"), "failed start remains unchecked and reports the validation error");
            Toggle(all);
            Pump();
            Check(!first.IsRunning && second.IsRunning && all.IsChecked is null && firstCheck.IsChecked == false, "global start shows mixed state when one output fails validation");
            second.StopGeneration();
            Pump();
            first.PropertyName = "Signal1";
            variables.Set("Enable", true);
            first.RunningPropertyName = "Enable";
            Pump();
            Check(first.IsRunning && firstCheck.Visibility == Visibility.Collapsed && all.IsChecked is null, "bound control hides its direct checkbox and updates the global state");
            first.RunningPropertyName = "";
            Pump();
            Check(firstCheck.Visibility == Visibility.Visible && firstCheck.IsChecked == true, "returning to direct mode retains actual running state");
            generator.StartStopPropertyName = "Enable";
            Pump();
            Check(all.Visibility == Visibility.Collapsed && first.IsRunning && second.IsRunning, "bound global control hides direct checkbox and starts outputs");
            variables.Set("Enable", false);
            Pump();
            Check(!first.IsRunning && !second.IsRunning && all.IsChecked == false, "bound global control still stops outputs");
            generator.StartStopPropertyName = "";
            Pump();
            Check(all.Visibility == Visibility.Visible && all.IsChecked == false, "global direct mode reflects the stopped state");
            first.StartGeneration();
            Pump();
            generator.RemoveOutputCommand.Execute(first);
            Pump();
            Check(all.IsChecked == false && !first.IsRunning, "removing a running output refreshes the aggregate");
            generator.LoadDocumentData(generator.SaveDocumentData());
            Pump();
            Check(all.IsChecked == false && generator.Outputs.Count == 1, "loading outputs refreshes the aggregate without restoring runtime state");
        }
        finally
        {
            generator.OnDocumentItemDetached();
            window.Close();
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static void Toggle(CheckBox checkbox) =>
        ((IToggleProvider)new CheckBoxAutomationPeer(checkbox).GetPattern(PatternInterface.Toggle)!).Toggle();

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
