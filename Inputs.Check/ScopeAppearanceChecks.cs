using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls;
using Controls.UI;
using FlexibleHMI.Interfaces;
using PropertyManager;
using VUMeter.UI;

internal static class ScopeAppearanceChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    private static System.Windows.Media.Color ColorOf(Brush brush) => ((SolidColorBrush)brush).Color;

    public static void Run()
    {
        var variables = new VariableHandler();
        var type = typeof(OscilloscopeView).Assembly.GetType("VUMeter.UI.OscilloscopeViewModel", true)!;
        var model = (BaseControlViewModel)Activator.CreateInstance(type, variables)!;
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new OscilloscopeView { DataContext = model };
        var details = new OscilloscopeDetails { DataContext = model, Width = 350 };
        var panel = new StackPanel(); panel.Children.Add(view); panel.Children.Add(details);
        var window = new Window { Content = panel, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var title = (TextBlock)view.FindName("ExternalTitleText");
            foreach (var (groupName, names) in new[]
            {
                ("LegendGroup", new[] { "LegendSelector" }),
                ("ScaleGroup", new[] { "ScaleColorSelector", "ShowScaleSelector", "HorizontalDivisionsSelector", "VerticalDivisionsSelector" }),
                ("TriggerGroup", new[] { "SpeedSelector", "TriggerEnabledSelector", "TriggerSourceSelector", "TriggerLevelSelector", "EdgeSelector" }),
                ("ChannelsGroup", new[] { "AddChannelButton" })
            })
            {
                var group = (Expander)details.FindName(groupName);
                Check(group.IsExpanded && names.All(name => Descendants(group).Contains(details.FindName(name))), groupName + " contains all requested settings");
                group.IsExpanded = false; Pump(); Check(!((FrameworkElement)details.FindName(names[0])).IsVisible, groupName + " collapses");
                group.IsExpanded = true; Pump(); Check(((FrameworkElement)details.FindName(names[0])).IsVisible, groupName + " reopens");
            }
            var channelsGroup = (Expander)details.FindName("ChannelsGroup");
            var channelBox = Descendants(channelsGroup).OfType<GroupBox>().Single();
            Check(Descendants(channelBox).OfType<PropertyValueSelector>().Count() == 5 && Descendants(channelBox).OfType<Button>().Any(button => Equals(button.Content, "Remove")), "channel controls and remove button are grouped");

            model.Bindings["Title"].PropertyName = "";
            model.Bindings["TitleColor"].PropertyName = "";
            model.Title = "Scope A";
            model.TitleColor = Colors.Red;
            Pump();
            Check(title.Text == "Scope A" && ColorOf(title.Foreground) == Colors.Red, "title text and color render from the base control");

            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            var restored = (BaseControlViewModel)Activator.CreateInstance(type, variables)!;
            ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText() && restored.Title == "Scope A", "appearance settings survive save and load");
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); window.Close(); }
    }
}
