using System.Collections;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class PlotDetailsChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object? Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item);
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
    private static void Click(Button button) { ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke(); Pump(); }
    private static void SetText(ComboBox editor, string value)
    {
        editor.Text = value;
        editor.GetBindingExpression(ComboBox.TextProperty)!.UpdateSource();
        Pump();
    }
    private static void SetText(TextBox editor, string value)
    {
        editor.Text = value;
        editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Pump();
    }

    public static void Run(bool scopeNamesOnly = false)
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        variables.Set("x", 5d);
        variables.Set("y", 10d);
        variables.Set("legend", true);
        var services = new ServiceCollection();
        services.AddSingleton<IVariableHandler>(variables);
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        services.AddSingleton(resources);
        var registrator = new AddinRegistrator();
        registrator.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        registrator.InitializeAddIn(provider, new DataTemplateManager(resources));

        foreach (var (typeName, viewType, detailsType, collectionName, addLabel) in new[]
        {
            ("XYControlViewModel", typeof(XYControlView), typeof(XYControlDetails), "Points", "Add point"),
            ("OscilloscopeViewModel", typeof(OscilloscopeView), typeof(OscilloscopeDetails), "Channels", "Add input")
        })
        {
            if (scopeNamesOnly && detailsType != typeof(OscilloscopeDetails)) continue;
            var type = typeof(XYPlot).Assembly.GetType("VUMeter.UI." + typeName, true)!;
            var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
            var registration = provider.GetServices<ViewTemplateRegistration>().Single(r => r.ViewModelType == type && r.View == ViewKind.MainView);
            Check(registration.Template.LoadContent().GetType() == detailsType, $"{typeName} right panel template");
            Check(Application.Current.Resources.Contains(new DataTemplateKey(type)), $"{typeName} implicit plot template");
            ((IDocumentItemDetached)model).OnDocumentItemReattached();
            var view = (FrameworkElement)Activator.CreateInstance(viewType)!;
            view.DataContext = model;
            var details = (FrameworkElement)registration.Template.LoadContent();
            details.DataContext = model;
            details.Width = 300;
            var content = new ContentControl { Content = model };
            var panel = new StackPanel();
            panel.Children.Add(view);
            panel.Children.Add(details);
            panel.Children.Add(content);
            var window = new Window { Content = panel, Width = 700, Height = 900, ShowInTaskbar = false };
            window.Show();
            Pump();
            Check(Descendants(content).Any(element => element.GetType() == viewType), $"{typeName} renders nested implicit view");
            Check(!Descendants(view).OfType<ComboBox>().Any() && !Descendants(view).OfType<TextBox>().Any(), $"{typeName} main plot has no configuration editors");
            var entries = (IList)Get(model, collectionName)!;
            Click(Descendants(details).OfType<Button>().Single(button => Equals(button.Content, addLabel)));
            Check(entries.Count == 2, $"{typeName} add through details");
            var entry = entries[1]!;
            if (details is XYControlDetails xy)
            {
                SetText((TextBox)xy.FindName("MinimumXEditor"), "-50");
                Check((double)Get(model, "MinimumX")! == -50, "XY bounds edit");
                SetText(Descendants(details).OfType<ComboBox>().Single(c => c.Name == "XPropertyEditor" && ReferenceEquals(c.DataContext, entry)), "x");
                SetText(Descendants(details).OfType<ComboBox>().Single(c => c.Name == "YPropertyEditor" && ReferenceEquals(c.DataContext, entry)), "y");
                var size = Descendants(details).OfType<TextBox>().Single(c => c.Name == "PointSizeEditor" && ReferenceEquals(c.DataContext, entry));
                SetText(size, "101");
                Check(Validation.GetHasError(size) && (double)Get(entry, "Size")! == 10, "XY size validation");
                SetText(size, "12");
                variables.Set("x", 15d);
                Pump();
                Check((Point?)Get(entry, "Position") == new Point(15, 10), "XY live position after editing");
            }
            else
            {
                var scope = (OscilloscopeDetails)details;
                var speed = (TextBox)((PropertyValueSelector)scope.FindName("SpeedSelector")).FindName("LiteralEditor");
                SetText(speed, "0");
                Check(((string)Get(model, "SpeedInputStatus")!).Length > 0, "oscilloscope speed validation");
                SetText(speed, "0.5");
                Check((double)Get(model, "Speed")! == 0.5, "oscilloscope timebase edit");
                var numericSelectors = Descendants(details).OfType<PropertyValueSelector>().Where(c => c.Kind == PropertyValueKind.Number && ReferenceEquals(c.DataContext, entry)).ToArray();
                var inputSource = (ComboBox)numericSelectors[0].FindName("SourceSelector");
                inputSource.SelectedItem = inputSource.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName")! == "Property: x");
                Pump();
                var amplitude = (TextBox)numericSelectors[1].FindName("LiteralEditor");
                SetText(amplitude, "2");
                Check((double)Get(entry, "Amplitude")! == 2, "oscilloscope channel edit");
                var sample = type.GetMethod("Sample", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                sample.Invoke(model, [100d]);
                Check(((IList)Get(entry, "Samples")!).Count > 0, "oscilloscope samples configured input");
            }
            if (details is OscilloscopeDetails)
            {
                var selector = (PropertyValueSelector)details.FindName("LegendSelector");
                var legendGroup = (Expander)details.FindName("LegendGroup");
                Check(Descendants(legendGroup).Contains(selector) && legendGroup.IsExpanded, "legend selector is grouped with titles");
                legendGroup.IsExpanded = false;
                Pump();
                Check(!selector.IsVisible, "title and legend group collapses");
                legendGroup.IsExpanded = true;
                ((CheckBox)selector.FindName("BooleanEditor")).IsChecked = true;
                Pump();
                Check(selector.IsVisible && (bool)Get(model, "EffectiveShowLegend")!, "oscilloscope manual legend edit");
                var source = (ComboBox)selector.FindName("SourceSelector");
                source.SelectedItem = source.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName")! == "Property: legend");
                variables.Remove("legend");
                Pump();
                Check(!selector.IsValid && !(bool)Get(model, "EffectiveShowLegend")! && (string)Get(model, "ShowLegendProperty")! == "legend" && (bool)Get(model, "ShowLegend")!, "missing legend property hides legend and retains direct setting");
                variables.Set("legend", true);
                Pump();
                Check(selector.IsValid && (bool)Get(model, "EffectiveShowLegend")!, "legend recovers when its property returns");
            }
            else
            {
                ((CheckBox)details.FindName("ShowLegendEditor")).IsChecked = true;
                Pump();
                Check((bool)Get(model, "EffectiveShowLegend")!, $"{typeName} manual legend edit");
                SetText((ComboBox)details.FindName("LegendPropertyEditor"), "legend");
            }
            variables.Set("legend", false);
            Pump();
            Check(!(bool)Get(model, "EffectiveShowLegend")!, $"{typeName} legend property edit");
            variables.Set("legend", true);
            Pump();
            if (details is OscilloscopeDetails)
            {
                var group = Descendants(details).OfType<GroupBox>().Single(item => ReferenceEquals(item.DataContext, entry));
                var nameSelector = Descendants(group).OfType<PropertyValueSelector>().Single(item => item.Kind == PropertyValueKind.String);
                Check((string)Get(entry, "DisplayName")! == "x", "unconfigured name follows input property");
                var editor = (TextBox)nameSelector.FindName("LiteralEditor");
                editor.Text = "Channel B";
                Pump();
                Check((string)Get(entry, "DisplayName")! == "Channel B" && group.Header is TextBlock heading && heading.Text == "Channel: Channel B" && Descendants(view).OfType<TextBlock>().Any(label => ReferenceEquals(label.DataContext, entry) && label.Text == "Channel B"), "direct channel name updates group and legend");
                variables.Set("channelInfo", new StructValue("Channel", new Dictionary<string, object?> { ["name"] = "Property channel" }));
                Pump();
                var nameSource = (ComboBox)nameSelector.FindName("SourceSelector");
                nameSource.SelectedItem = nameSource.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName")! == "Property: channelInfo.name");
                Pump();
                Check((string)Get(entry, "DisplayName")! == "Property channel" && (string)Get(entry, "ChannelName")! == "Channel B", "bound channel name retains direct name");
                Check(((IPropertyUsageProvider)model).GetPropertyReferences().Any(reference => reference.PropertyName == "channelInfo.name" && reference.RootPropertyName == "channelInfo"), "channel name property usage includes struct root");
                var dirty = 0;
                ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
                Task.Run(() => variables.TrySetStructField("channelInfo", "name", "Live channel")).GetAwaiter().GetResult();
                Pump();
                Check((string)Get(entry, "DisplayName")! == "Live channel" && dirty == 0 && Descendants(view).OfType<TextBlock>().Any(label => ReferenceEquals(label.DataContext, entry) && label.Text == "Live channel"), "live channel name updates legend without dirtying document");
                ((IDocumentItemDetached)model).OnDocumentItemDetached();
                variables.TrySetStructField("channelInfo", "name", "Reattached channel");
                Pump();
                Check((string)Get(entry, "DisplayName")! == "Live channel", "detached oscilloscope ignores name changes");
                ((IDocumentItemDetached)model).OnDocumentItemReattached();
                Pump();
                Check((string)Get(entry, "DisplayName")! == "Reattached channel" && dirty == 0, "reattachment refreshes channel name");
                variables.Set("channelInfo", new StructValue("Channel", new Dictionary<string, object?> { ["name"] = 42 }));
                Pump();
                Check((string)Get(entry, "DisplayName")! == "Channel B" && ((string)Get(entry, "NameStatus")!).Length > 0 && !nameSelector.IsValid, "invalid name reports error and uses direct name");
                variables.Remove("channelInfo");
                Pump();
                Check((string)Get(entry, "NameProperty")! == "channelInfo.name" && (string)Get(entry, "DisplayName")! == "Channel B", "missing channel name stays selected");
                variables.Set("channelInfo", new StructValue("Channel", new Dictionary<string, object?> { ["name"] = "Recovered" }));
                Pump();
                Check((string)Get(entry, "DisplayName")! == "Recovered" && nameSelector.IsValid, "channel name recovers");
                nameSource.SelectedIndex = 0;
                Pump();
                Check((string)Get(entry, "DisplayName")! == "Channel B" && editor.Text == "Channel B", "direct channel name restored");
                editor.Text = "";
                Pump();
                Check((string)Get(entry, "DisplayName")! == "", "explicitly empty channel name is supported");
                editor.Text = "Channel B";
                nameSource.SelectedItem = nameSource.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName")! == "Property: channelInfo.name");
                Pump();
            }
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), $"{typeName} copy persists settings");
            var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!;
            ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), $"{typeName} settings round trip");
            if (details is OscilloscopeDetails)
            {
                var restoredChannel = ((IList)Get(restored, "Channels")!)[1]!;
                Check((string)Get(restoredChannel, "DisplayName")! == "Recovered" && (string)Get(restoredChannel, "ChannelName")! == "Channel B" && (string)Get(restoredChannel, "NameProperty")! == "channelInfo.name", "saved channel name and source restore");
                var legacy = System.Text.Json.Nodes.JsonNode.Parse(saved.GetRawText())!;
                foreach (var channel in legacy["Channels"]!.AsArray()) { channel!.AsObject().Remove("ChannelName"); channel.AsObject().Remove("NameProperty"); }
                using var legacyDocument = System.Text.Json.JsonDocument.Parse(legacy.ToJsonString());
                ((ITreeItemDocumentData)restored).LoadDocumentData(legacyDocument.RootElement);
                Check((string)Get(((IList)Get(restored, "Channels")!)[1]!, "DisplayName")! == "x", "legacy channel uses input property as name");
            }
            Click(Descendants(details).OfType<Button>().Single(button => Equals(button.Content, "Remove") && ReferenceEquals(button.DataContext, entry)));
            Check(entries.Count == 1, $"{typeName} remove through details");
            if (!scopeNamesOnly) Click(Descendants(view).OfType<Button>().Single(button => Equals(button.Content, details is XYControlDetails ? "Clear trails" : "Clear")));
            ((IDocumentItemDetached)model).OnDocumentItemDetached();
            window.Close();
        }
    }
}
