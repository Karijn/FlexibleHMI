using CommunicationManager.Interfaces;
using CommunicationManager.UI;
using CommunicationManager.ViewModels;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.Templates;
using FlexibleHMI.ViewModels;
using FlexibleHMI.Views;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;
using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using RuntimeManager = CommunicationManager.CommunicationManager;

internal static class CommunicationChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("Existing", 0);
        var device = new FakeSerialPort();
        using var runtime = new RuntimeManager(variables, new StructTypeRegistry(variables), device);
        var manager = new CommunicationManagerViewModel(() => runtime, variables, new DirectMessageHistoryStore());
        var channel = manager.Channels[0];
        channel.PortName = "test";
        channel.Mappings.Add(new CommunicationMappingViewModel("Existing", "alias"));
        Check(manager.GetPropertyReferences().Any(reference => reference.PropertyName == "Existing" && reference.Location.Contains("alias")) &&
              manager.GetPropertyReferences().All(reference => reference.PropertyName != "alias"), "usage references internal mapping names");
        var log = new CommunicationLogView { DataContext = manager };
        var views = new StackPanel();
        views.Children.Add(new CommunicationManagerView { DataContext = manager });
        views.Children.Add(log);
        var window = new Window { Content = views, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        Pump();
        var nameToggle = (ToggleButton)log.FindName("MessageNameToggle");
        var nameSummary = (TextBlock)log.FindName("MessageNameSummary");
        Check(manager.SelectedMessages == "No items" && nameSummary.Text == "No items", "empty filter shows no items");
        channel.StartCommand.Execute(null);
        Check(channel.IsRunning, "channel connects");
        Task.Run(() => device.Receive("!alias:1")).GetAwaiter().GetResult();
        Pump();
        Check(manager.SelectedMessages == "All items" && nameSummary.Text == "All items", "one checked option represents all items");
        Check(manager.Messages.Any(entry => entry.Direction == "Incoming" && entry.PortName == "test" && entry.Message == "!alias:1"), "incoming messages appear in the communication log");
        channel.DirectMessage = "!manual:ping";
        channel.SendDirectMessageCommand.Execute(null);
        Pump();
        Check(manager.Messages.Any(entry => entry.Direction == "Outgoing" && entry.PortName == "test" && entry.Message == "!manual:ping"), "outgoing messages appear in the communication log");
        Check(manager.MessageTypeFilters.Contains("Incoming") && manager.MessageTypeFilters.Contains("Outgoing"), "message types are added to the filter automatically");
        manager.Messages.Add(new CommunicationLogEntry(DateTime.Now, "test", "Diagnostic", "connection diagnostic"));
        Check(manager.MessageTypeFilters.Contains("Diagnostic"), "new message types are added to the filter automatically");
        manager.SelectedMessageTypeFilter = "Diagnostic";
        Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Single().Message == "connection diagnostic", "message type filter shows matching log entries");
        manager.SelectedMessageTypeFilter = "All message types";
        Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Count() == manager.Messages.Count, "all message types filter shows the complete log");
        nameToggle.IsChecked = true;
        Pump();
        var popup = (Popup)log.FindName("MessageNamePopup");
        Check(popup.IsOpen && nameSummary.Text == "All items", "message-name dropdown opens with a selection summary");
        var filters = (ItemsControl)log.FindName("MessageNameFiltersControl");
        var aliasFilter = manager.MessageNameFilters.Single(filter => filter.Direction == "Incoming" && filter.ExternalName == "alias");
        var manualFilter = manager.MessageNameFilters.Single(filter => filter.Direction == "Outgoing" && filter.ExternalName == "manual");
        var unnamedFilter = manager.MessageNameFilters.Single(filter => filter.Direction == "Diagnostic" && filter.ExternalName is null);
        Check(manager.MessageNameFilters.All(filter => filter.IsChecked) && manualFilter.Label == "Outgoing: !manual", "discovered direction/name pairs are checked and labeled");
        var aliasCheckBox = Descendants(filters).OfType<CheckBox>().Single(box => ReferenceEquals(box.DataContext, aliasFilter));
        aliasCheckBox.IsChecked = false;
        Pump();
        Check(manager.SelectedMessages == "Multiple items" && nameSummary.Text == "Multiple items", "multiple checked names update the dropdown summary");
        var messageList = (ListView)log.FindName("MessageListView");
        Check(!aliasFilter.IsChecked && messageList.Items.Count == 2 &&
              manager.FilteredMessages.Cast<CommunicationLogEntry>().All(entry => entry.ExternalName != "alias"),
            "unchecked message names are hidden in the displayed log");
        channel.DirectMessage = "!alias:2:extra";
        channel.SendDirectMessageCommand.Execute(null);
        device.Receive("!alias:3");
        Pump();
        var outgoingAlias = manager.MessageNameFilters.Single(filter => filter.Direction == "Outgoing" && filter.ExternalName == "alias");
        Check(outgoingAlias.IsChecked && !aliasFilter.IsChecked &&
              manager.FilteredMessages.Cast<CommunicationLogEntry>().Any(entry => entry.Message == "!alias:2:extra") &&
              manager.FilteredMessages.Cast<CommunicationLogEntry>().All(entry => entry.Message != "!alias:3"), "outgoing name is independently discovered and incoming selection is retained");
        Check(Descendants(filters).OfType<CheckBox>().Any(box => ReferenceEquals(box.DataContext, outgoingAlias)), "outgoing filter appears in dropdown");
        outgoingAlias.IsChecked = false;
        aliasFilter.IsChecked = true;
        Pump();
        Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Any(entry => entry.Message == "!alias:3") &&
              manager.FilteredMessages.Cast<CommunicationLogEntry>().All(entry => entry.Message != "!alias:2:extra"), "outgoing checkbox hides sent entries independently of incoming entries");
        aliasFilter.IsChecked = false;
        manager.SelectedMessageTypeFilter = "Outgoing";
        Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Single().Message == "!manual:ping", "message name and type filters combine");
        manager.Messages.Add(new CommunicationLogEntry(DateTime.Now, "test", "Incoming", "!NewName:1"));
        var newFilter = manager.MessageNameFilters.Single(filter => filter.ExternalName == "NewName");
        Check(newFilter.IsChecked && !aliasFilter.IsChecked, "new names are checked without changing existing choices");
        manager.SelectedMessageTypeFilter = "All message types";
        Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Any(entry => entry.Message == "!NewName:1"),
            "newly discovered names are visible when their direction matches");
        Pump();
        Check(Descendants(filters).OfType<CheckBox>().Any(box => ReferenceEquals(box.DataContext, newFilter) && box.IsChecked == true),
            "newly discovered names appear as checked boxes");
        manualFilter.IsChecked = false;
        newFilter.IsChecked = false;
        Pump();
        Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Single().Message == "connection diagnostic" &&
              nameSummary.Text == "Diagnostic: (No external name)", "single checked name is displayed in the summary");
        var deselectAll = (Button)log.FindName("DeselectAllMessageNamesButton");
        ((IInvokeProvider)new ButtonAutomationPeer(deselectAll).GetPattern(PatternInterface.Invoke)!).Invoke();
        Pump();
        Check(manager.MessageNameFilters.All(filter => !filter.IsChecked) &&
              !manager.FilteredMessages.Cast<CommunicationLogEntry>().Any() && nameSummary.Text == "No items",
            "deselect all clears checkboxes, messages, and summary");
        manager.Messages.Add(new CommunicationLogEntry(DateTime.Now, "test", "Incoming", "!AfterDeselect:1"));
        Pump();
        Check(manager.MessageNameFilters.Single(filter => filter.ExternalName == "AfterDeselect").IsChecked &&
              manager.FilteredMessages.Cast<CommunicationLogEntry>().Single().Message == "!AfterDeselect:1" &&
              nameSummary.Text == "Incoming: !AfterDeselect", "new names remain selected after deselect all");
        manager.SelectedMessageTypeFilter = "Outgoing";
        Pump();
        Check(nameSummary.Text == "Incoming: !AfterDeselect", "summary is independent of the direction filter");
        var selectAll = (Button)log.FindName("SelectAllMessageNamesButton");
        ((IInvokeProvider)new ButtonAutomationPeer(selectAll).GetPattern(PatternInterface.Invoke)!).Invoke();
        Pump();
        Check(manager.MessageNameFilters.All(filter => filter.IsChecked) && nameSummary.Text == "All items" &&
              manager.FilteredMessages.Cast<CommunicationLogEntry>().All(entry => entry.Direction == "Outgoing"),
            "select all checks all names while retaining the direction filter");
        manager.SelectedMessageTypeFilter = "All message types";
        Pump();
        Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Count() == manager.Messages.Count, "select all restores the complete log");
        nameToggle.IsChecked = false;
        Check(channel.Mappings[0].PropertyName == "Existing", "value updates preserve configured mapping");
        Task.Run(() => device.Receive("!Discovered:2")).GetAwaiter().GetResult();
        Pump();
        Check(channel.Mappings.Count == 1 && !variables.GetVariableNames().Contains("Discovered"), "new scalar waits for approval");
        channel.AcceptComplexValueCommand.Execute(channel.PendingComplexValues.Single());
        Check(channel.Mappings.Count == 2, "approved mapping appears");
        Check(channel.Mappings[0].PropertyName == "Existing", "discovery preserves configured mapping");
        Check(channel.Mappings[1].PropertyName == "Discovered", "discovered mapping targets discovered property");
        Task.Run(() => device.Receive("!Discovered:3")).GetAwaiter().GetResult();
        Pump();
        Check(channel.Mappings[1].PropertyName == "Discovered", "subsequent updates preserve discovered mapping");
        Check(variables.Get<int>("Discovered") == 3, "subsequent messages update discovered property");
        variables.Set("Before", 10);
        Pump();
        channel.RefreshPropertiesCommand.Execute(null);
        Check(channel.Mappings[0].PropertyName == "Existing" && channel.Mappings[1].PropertyName == "Discovered", "property additions and manual refresh preserve mappings");
        variables.Remove("Existing");
        Pump();
        Check(channel.Mappings[0].PropertyName == "Existing", "removing a property does not erase its mapping");
        variables.Set("Existing", 1);
        Pump();
        var savedMappings = manager.SaveDocumentData().GetProperty("Channels")[0].GetProperty("Mappings");
        Check(savedMappings[0].GetProperty("PropertyName").GetString() == "Existing" &&
              savedMappings[1].GetProperty("PropertyName").GetString() == "Discovered", "saved mappings retain their property names");
        Task.Run(() => device.Receive("!Discovered:not-an-integer")).GetAwaiter().GetResult();
        Pump();
        Check(channel.Status.Contains("not a valid value") && variables.Get<int>("Discovered") == 3, "invalid values report an error without changing the property");
        channel.StopCommand.Execute(null);
        channel.StartCommand.Execute(null);
        Check(channel.IsRunning, "channel reconnects using displayed mappings");
        Task.Run(() => device.Receive("!alias:4")).GetAwaiter().GetResult();
        Task.Run(() => device.Receive("!Discovered:5")).GetAwaiter().GetResult();
        Pump();
        Check(variables.Get<int>("Existing") == 4 && variables.Get<int>("Discovered") == 5, "both routes remain connected after reconnect");
        CheckDirectMessageEditors(log, views, channel, device);
        CheckLogLayout(manager, variables);
        CheckMultipleDirectMessageChannels();
        CheckDirectionalFilters();
        CheckLiveMappingEdits();
        CommunicationConnectionNameChecks.Run();
        CommunicationConnectionControlChecks.Run();
        CommunicationShutdownRecoveryChecks.Run();
        CommunicationMappingPersistenceChecks.Run();
        CommunicationNotMappedChecks.Run();
        MqttPersistenceChecks.Run();
        MqttConnectionChecks.Run();
        MqttConnectionControlChecks.Run();
        MqttRuntimeChecks.Run();
        MqttAuthenticationChecks.Run();
        MqttPayloadMappingChecks.Run();
        window.Close();
        manager.StopRuntimeActivity();
    }

    private static void CheckDirectionalFilters()
    {
        var variables = new VariableHandler();
        var devices = new List<FakeSerialPort>();
        var manager = new CommunicationManagerViewModel(() =>
        {
            var device = new FakeSerialPort();
            devices.Add(device);
            return new RuntimeManager(variables, new StructTypeRegistry(variables), device);
        }, variables, new DirectMessageHistoryStore());
        manager.AddChannelCommand.Execute(null);
        manager.Channels[0].PortName = "first";
        manager.Channels[1].PortName = "second";
        foreach (var channel in manager.Channels) channel.StartCommand.Execute(null);
        devices[0].Receive("!same:1");
        manager.DeselectAllMessageNamesCommand.Execute(null);
        Task.Run(() => devices[0].WriteLine("!same:2")).GetAwaiter().GetResult();
        Pump();
        var incoming = manager.MessageNameFilters.Single(filter => filter.Direction == "Incoming" && filter.ExternalName == "same");
        var outgoing = manager.MessageNameFilters.Single(filter => filter.Direction == "Outgoing" && filter.ExternalName == "same");
        Check(!incoming.IsChecked && outgoing.IsChecked && manager.FilteredMessages.Cast<CommunicationLogEntry>().Single().Message == "!same:2", "new outgoing pair is checked after deselect all, including background sends");
        outgoing.IsChecked = false;
        devices[1].WriteLine("!same:3");
        devices[1].WriteLine("!Same:4");
        devices[0].Receive("plain incoming");
        devices[1].WriteLine("plain outgoing");
        Pump();
        Check(manager.MessageNameFilters.Count(filter => filter.Direction == "Outgoing" && filter.ExternalName == "same") == 1 &&
              !manager.FilteredMessages.Cast<CommunicationLogEntry>().Any(entry => entry.ExternalName == "same"), "outgoing choice applies across channels");
        Check(manager.MessageNameFilters.Single(filter => filter.Direction == "Outgoing" && filter.ExternalName == "Same").IsChecked, "outgoing names remain case-sensitive");
        var incomingUnnamed = manager.MessageNameFilters.Single(filter => filter.Direction == "Incoming" && filter.ExternalName is null);
        var outgoingUnnamed = manager.MessageNameFilters.Single(filter => filter.Direction == "Outgoing" && filter.ExternalName is null);
        outgoingUnnamed.IsChecked = false;
        Check(incomingUnnamed.IsChecked && manager.FilteredMessages.Cast<CommunicationLogEntry>().Any(entry => entry.Message == "plain incoming") &&
              !manager.FilteredMessages.Cast<CommunicationLogEntry>().Any(entry => entry.Message == "plain outgoing"), "unnamed entries are filtered independently by direction");
        manager.StopRuntimeActivity();
    }

    private static void CheckLiveMappingEdits()
    {
        var variables = new VariableHandler();
        variables.Set("First", 1);
        variables.Set("Second", 2);
        var device = new FakeSerialPort();
        using var runtime = new RuntimeManager(variables, new StructTypeRegistry(variables), device);
        var manager = new CommunicationManagerViewModel(() => runtime, variables, new DirectMessageHistoryStore());
        var channel = manager.Channels[0];
        channel.PortName = "test";
        channel.Mappings.Add(new CommunicationMappingViewModel("First", "alias"));
        var view = new CommunicationManagerView { DataContext = manager };
        var window = new Window { Content = view, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        channel.StartCommand.Execute(null);
        channel.StopCommand.Execute(null);
        channel.StartCommand.Execute(null);
        Pump();
        var add = Descendants(view).OfType<Button>().Single(button => Equals(button.Content, "Add mapping"));
        var apply = Descendants(view).OfType<Button>().Single(button => Equals(button.Content, "Apply mappings"));
        var grid = Descendants(view).OfType<DataGrid>().Single(grid => ReferenceEquals(grid.ItemsSource, channel.Mappings));
        Check(add.IsEnabled && apply.IsEnabled && grid.IsEnabled, "mapping editor is enabled after reconnect");
        channel.Mappings[0].PropertyName = "Second";
        device.Receive("!alias:3");
        Check(variables.Get<int>("First") == 3 && variables.Get<int>("Second") == 2, "unapplied edits do not change active mappings");
        ((IInvokeProvider)new ButtonAutomationPeer(add).GetPattern(PatternInterface.Invoke)!).Invoke();
        Pump();
        var added = channel.Mappings.Last();
        Check(added.PropertyName == string.Empty && added.ExternalName == "First" && !added.IsNotMapped, "new mapping starts without a selected property and retains the external name default");
        added.PropertyName = "First";
        added.ExternalName = "newAlias";
        added.SendUpdates = true;
        ((IInvokeProvider)new ButtonAutomationPeer(apply).GetPattern(PatternInterface.Invoke)!).Invoke();
        Pump();
        Check(channel.Status == "Mappings applied." && device.Written.LastOrDefault() == "!newAlias:3", $"applying adds route and sends its initial value: {channel.Status}; sent: {string.Join(", ", device.Written)}");
        var sentFilter = manager.MessageNameFilters.Single(filter => filter.Direction == "Outgoing" && filter.ExternalName == "newAlias");
        Check(sentFilter.IsChecked && manager.FilteredMessages.Cast<CommunicationLogEntry>().Any(entry => entry.Message == "!newAlias:3"), "mapped outgoing messages are discovered in the filter");
        sentFilter.IsChecked = false;
        device.Receive("!alias:4");
        device.Receive("!newAlias:5");
        Check(variables.Get<int>("Second") == 4 && variables.Get<int>("First") == 5, "applied changes immediately route messages");
        Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Any(entry => entry.Direction == "Incoming" && entry.Message == "!newAlias:5") &&
              manager.FilteredMessages.Cast<CommunicationLogEntry>().All(entry => entry.Direction != "Outgoing" || entry.ExternalName != "newAlias"), "mapped outgoing filter does not hide incoming route");
        var sends = device.Written.Count;
        channel.ApplyMappingsCommand.Execute(null);
        Check(device.Written.Count == sends, "applying unchanged routes does not resend values");
        added.ExternalName = "alias";
        channel.ApplyMappingsCommand.Execute(null);
        Check(channel.Status.Contains("more than once") && channel.IsRunning, "invalid draft reports an error without disconnecting");
        device.Receive("!newAlias:6");
        Check(variables.Get<int>("First") == 6, "failed apply preserves previous active routes");
        added.ExternalName = "newAlias";
        device.Receive("!Awaiting:12");
        Check(channel.PendingComplexValues.Single().ExternalName == "Awaiting", "new message remains pending");
        var waitingMapping = new CommunicationMappingViewModel("Missing", "Awaiting");
        channel.Mappings.Add(waitingMapping);
        channel.ApplyMappingsCommand.Execute(null);
        Check(channel.Status.Contains("existing property") && channel.PendingComplexValues.Count == 1, "pending review cannot map to a nonexistent property");
        waitingMapping.PropertyName = "First";
        channel.ApplyMappingsCommand.Execute(null);
        Check(channel.Status == "Mappings applied." && channel.PendingComplexValues.Count == 0 && variables.Get<int>("First") == 6, "explicit mapping resolves pending review without replaying its value");
        device.Receive("!Awaiting:8");
        Check(variables.Get<int>("First") == 8, "later messages use the explicit mapping");
        channel.Mappings.Remove(waitingMapping);
        channel.Mappings.Remove(added);
        channel.ApplyMappingsCommand.Execute(null);
        Check(channel.Status == "Mappings applied.", "mapping removal can be applied while connected");
        Task.Run(() => device.Receive("!Queued:10")).GetAwaiter().GetResult();
        var queuedMapping = new CommunicationMappingViewModel("First", "Queued");
        channel.Mappings.Add(queuedMapping);
        channel.ApplyMappingsCommand.Execute(null);
        Pump();
        Check(channel.Status == "Mappings applied." && channel.PendingComplexValues.All(item => item.ExternalName != "Queued"), "late pending notifications do not recreate a resolved review");
        device.Receive("!Queued:11");
        Check(variables.Get<int>("First") == 11, "background-discovered message uses explicit mapping");
        channel.Mappings.Remove(queuedMapping);
        device.Receive("!Ignored:1");
        channel.DismissComplexValueCommand.Execute(channel.PendingComplexValues.Single());
        var ignoredMapping = new CommunicationMappingViewModel("First", "Ignored");
        channel.Mappings.Add(ignoredMapping);
        channel.ApplyMappingsCommand.Execute(null);
        Check(channel.Status.Contains("ignored until reconnect"), "ignored messages are not silently reenabled");
        channel.Mappings.Remove(ignoredMapping);
        channel.ApplyMappingsCommand.Execute(null);
        variables.Set("First", 7);
        Check(device.Written.Count == sends, "removed outgoing mapping no longer sends changes");
        variables.Set("Late", 0);
        Task.Run(() => device.Receive("!Late:9")).GetAwaiter().GetResult();
        channel.ApplyMappingsCommand.Execute(null);
        Check(channel.Status.Contains("discovered while editing") && variables.Get<int>("Late") == 9, "unobserved discovery is not removed by apply");
        Pump();
        Check(channel.Mappings.Any(mapping => mapping.ExternalName == "Late"), "background discovery appears in the editor");
        channel.ApplyMappingsCommand.Execute(null);
        Check(channel.Status == "Mappings applied.", "apply succeeds after discovery reaches the editor");
        channel.StopCommand.Execute(null);
        Pump();
        Check(!apply.IsEnabled && add.IsEnabled, "mapping editing remains available while disconnected");
        window.Close();
        channel.Dispose();
    }

    private static void CheckDirectMessageEditors(CommunicationLogView log, StackPanel views, CommunicationChannelViewModel channel, FakeSerialPort device)
    {
        ((Expander)log.FindName("DirectMessageExpander")).IsExpanded = true;
        Pump();
        var logEditor = Descendants(log).OfType<DirectMessageView>().Single();
        var managerEditor = Descendants(views.Children[0]).OfType<DirectMessageView>().Single();
        var logText = (TextBox)logEditor.FindName("DirectMessageTextBox");
        var managerText = (TextBox)managerEditor.FindName("DirectMessageTextBox");
        var send = (Button)logEditor.FindName("SendButton");
        logText.Text = "!log:sent";
        Pump();
        Check(managerText.Text == "!log:sent" && send.IsEnabled, "direct-message draft is shared between views");
        ((IInvokeProvider)new ButtonAutomationPeer(send).GetPattern(PatternInterface.Invoke)!).Invoke();
        Pump();
        Check(device.Written.Last() == "!log:sent" && managerText.Text == string.Empty, "log editor sends and clears the shared draft");
        var key = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(logText)!, 0, Key.Up)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent
        };
        logText.RaiseEvent(key);
        Pump();
        Check(key.Handled && logText.Text == "!log:sent" && managerText.Text == "!log:sent", "log editor recalls shared history");
        var enter = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(logText)!, 0, Key.Enter)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent
        };
        logText.RaiseEvent(enter);
        Pump();
        Check(enter.Handled && device.Written.Last() == "!log:sent" && logText.Text == string.Empty,
            "enter sends the recalled message from the log");
        logText.Text = "draft";
        channel.StopCommand.Execute(null);
        Pump();
        Check(!logText.IsEnabled && !send.IsEnabled, "log editor cannot send while disconnected");
        channel.StartCommand.Execute(null);
        Pump();
        Check(logText.IsEnabled && send.IsEnabled, "log editor re-enables after reconnect");
        logText.Text = string.Empty;
    }

    private static void CheckMultipleDirectMessageChannels()
    {
        var variables = new VariableHandler();
        var devices = new List<FakeSerialPort>();
        var manager = new CommunicationManagerViewModel(() =>
        {
            var device = new FakeSerialPort();
            devices.Add(device);
            return new RuntimeManager(variables, new StructTypeRegistry(variables), device);
        }, variables, new DirectMessageHistoryStore());
        manager.AddChannelCommand.Execute(null);
        manager.Channels[0].PortName = "first";
        manager.Channels[1].PortName = "second";
        foreach (var channel in manager.Channels) channel.StartCommand.Execute(null);
        var log = new CommunicationLogView { DataContext = manager };
        var window = new Window { Content = log, Width = 700, Height = 500, ShowInTaskbar = false };
        window.Show();
        ((Expander)log.FindName("DirectMessageExpander")).IsExpanded = true;
        Pump();
        var editors = Descendants(log).OfType<DirectMessageView>().ToArray();
        Check(editors.Length == 2, "log provides one direct-message editor per channel");
        var editor = editors.Single(view => ReferenceEquals(view.DataContext, manager.Channels[1]));
        ((TextBox)editor.FindName("DirectMessageTextBox")).Text = "!second:message";
        Pump();
        var send = (Button)editor.FindName("SendButton");
        ((IInvokeProvider)new ButtonAutomationPeer(send).GetPattern(PatternInterface.Invoke)!).Invoke();
        Pump();
        Check(devices[0].Written.Count == 0 && devices[1].Written.SequenceEqual(["!second:message"]),
            "direct message is sent only through its selected channel");
        manager.RemoveChannelCommand.Execute(manager.Channels[0]);
        Pump();
        Check(Descendants(log).OfType<DirectMessageView>().Count() == 1, "removed channels disappear from the log editor");
        window.Close();
        manager.StopRuntimeActivity();
    }

    private static void CheckLogLayout(CommunicationManagerViewModel manager, VariableHandler variables)
    {
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        var services = new ServiceCollection();
        foreach (var kind in kinds)
        {
            services.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new LayoutNode((string)key!));
        }

        using var provider = services.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind,
            TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var settings = DispatchProxy.Create<IUserSettingsService, GridDragChecks.Fake<IUserSettingsService>>();
        var viewModel = new MainWindowViewModel(
            DispatchProxy.Create<IConfirmationService, GridDragChecks.Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, GridDragChecks.Fake<IThemeService>>(),
            DispatchProxy.Create<ITreeDocumentService, GridDragChecks.Fake<ITreeDocumentService>>(),
            DispatchProxy.Create<ITreeDocumentProperties, GridDragChecks.Fake<ITreeDocumentProperties>>(), settings, creators);
        viewModel.RootItems.Remove(viewModel.RootItems.Single(item => item.Kind == "communicationManager"));
        viewModel.RootItems.Add(manager);
        new DataTemplateManager(new ResourceDictionary()).RegisterKeyedTemplate<CommunicationLogView>("CommunicationLog");
        var selector = new ViewTemplateSelector(ViewKind.MainView, [], new DataTemplate());
        var window = new MainWindow(viewModel, settings, selector, selector) { Width = 900, Height = 700, ShowInTaskbar = false };
        window.Show();
        var tab = Descendants(window).OfType<TabItem>().Single(item => Equals(item.Header, "Communication Log"));
        tab.IsSelected = true;
        Pump();

        var log = Descendants(window).OfType<CommunicationLogView>().Single();
        var list = (ListView)log.FindName("MessageListView");
        var host = (ItemsControl)tab.Content;
        Check(Math.Abs(log.ActualHeight - host.ActualHeight) < 1 && list.ActualHeight > 100,
            "communication log fills the available tab height");
        for (var index = 0; index < 100; index++)
        {
            manager.Messages.Add(new CommunicationLogEntry(DateTime.Now, "test", "Incoming", $"!layout:{index}"));
        }
        Pump();
        var scrollViewer = Descendants(list).OfType<ScrollViewer>().First();
        Check(Math.Abs(log.ActualHeight - host.ActualHeight) < 1 && scrollViewer.ScrollableHeight > 0,
            "message history scrolls inside the available tab height");
        var initialListHeight = list.ActualHeight;
        var initialListWidth = list.ActualWidth;
        window.Height = 500;
        window.Width = 700;
        Pump();
        Check(list.ActualHeight < initialListHeight - 100 && list.ActualWidth < initialListWidth - 100 &&
              Math.Abs(log.ActualHeight - host.ActualHeight) < 1 && Math.Abs(log.ActualWidth - host.ActualWidth) < 1 &&
              scrollViewer.ScrollableWidth > 0, "communication log resizes with its parent and scrolls horizontally");

        using var secondRuntime = new RuntimeManager(variables, new StructTypeRegistry(variables), new FakeSerialPort());
        var secondManager = new CommunicationManagerViewModel(() => secondRuntime, variables, new DirectMessageHistoryStore());
        viewModel.RootItems.Add(secondManager);
        Pump();
        var logs = Descendants(window).OfType<CommunicationLogView>().ToArray();
        Check(logs.Length == 2 && logs.All(view => view.ActualHeight > 0 && Math.Abs(view.ActualHeight * 2 - host.ActualHeight) < 1),
            "multiple communication logs share the available height");
        viewModel.RootItems.Remove(manager);
        viewModel.RootItems.Remove(secondManager);
        secondManager.StopRuntimeActivity();
        window.Close();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private sealed class LayoutNode(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => 0;
        public override string ChildRule => "No children";
        public override TreeItemNode Copy() => Copy(new LayoutNode(kind));
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class FakeSerialPort : ISerialPortDevice
    {
        public event EventHandler<CommunicationMessageEventArgs>? MessageReceived;
        public event EventHandler<CommunicationMessageEventArgs>? MessageSent;
        public event EventHandler<CommunicationErrorEventArgs>? ErrorOccurred { add { } remove { } }
        public IReadOnlyList<string> GetPortNames() => ["test"];
        public List<string> Written { get; } = [];
        public void Open(string portName, int baudRate) { }
        public void Close() { }
        public void Dispose() { }
        public void WriteLine(string message)
        {
            Written.Add(message);
            MessageSent?.Invoke(this, new CommunicationMessageEventArgs(message));
        }
        public void Receive(string message) => MessageReceived?.Invoke(this, new CommunicationMessageEventArgs(message));
    }
}
