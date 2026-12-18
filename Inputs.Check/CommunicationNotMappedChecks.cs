using CommunicationManager.Interfaces;
using CommunicationManager.UI;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VariabeleManager;
using RuntimeManager = CommunicationManager.CommunicationManager;

internal static class CommunicationNotMappedChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("Value", 1);
        var registry = new StructTypeRegistry(variables);
        var devices = new List<FakeSerialPort>();
        var manager = new CommunicationManagerViewModel(() =>
        {
            var device = new FakeSerialPort();
            devices.Add(device);
            return new RuntimeManager(variables, registry, device);
        }, variables, new DirectMessageHistoryStore());
        var channel = manager.Channels[0];
        var device = devices[0];
        channel.PortName = "test";
        var mapping = new CommunicationMappingViewModel("Value", "value") { SendUpdates = true };
        channel.Mappings.Add(mapping);
        var view = new CommunicationManagerView { DataContext = manager };
        var window = new Window { Content = view, Width = 1000, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var checkbox = Descendants(view).OfType<CheckBox>().Single(box => ReferenceEquals(box.DataContext, mapping) && box.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "IsNotMapped");
            channel.StartCommand.Execute(null);
            Check(channel.IsRunning && device.Written.SequenceEqual(["!value:1"]), "mapped connection sends its initial value");
            channel.AddMappingCommand.Execute(null);
            var draft = channel.Mappings.Last();
            Pump();
            var propertySelector = Descendants(view).OfType<ComboBox>().Single(box => ReferenceEquals(box.DataContext, draft) && box.GetBindingExpression(ComboBox.TextProperty)?.ParentBinding.Path.Path == "PropertyName");
            Check(draft.PropertyName == "" && propertySelector.Text == "" && propertySelector.SelectedItem is null && draft.ExternalName == "Value" && !draft.IsNotMapped, $"new mapping starts unbound rather than ignored: property='{draft.PropertyName}', text='{propertySelector.Text}', selection='{propertySelector.SelectedItem}', external='{draft.ExternalName}', ignored={draft.IsNotMapped}");
            var draftCopy = (CommunicationManagerViewModel)manager.Copy();
            Check(draftCopy.Channels[0].Mappings.Last().PropertyName == "" && draftCopy.Channels[0].Mappings.Last().ExternalName == "Value", "unbound draft persists without changing its external name");
            draftCopy.StopRuntimeActivity();
            draft.ExternalName = "new";
            channel.ApplyMappingsCommand.Execute(null);
            Check(channel.Status.Contains("Unable to apply mappings") && channel.IsRunning, "unbound draft cannot silently replace active mappings");
            device.Receive("!value:2");
            Check(variables.Get<int>("Value") == 2, "existing mapping remains active after unbound draft is rejected");
            propertySelector.SelectedItem = "Value";
            Pump();
            Check(draft.PropertyName == "Value", "selecting a variable updates the new mapping");
            channel.ApplyMappingsCommand.Execute(null);
            Check(channel.Status == "Mappings applied.", "selecting a variable allows the new mapping to be applied");
            channel.Mappings.Remove(draft);
            channel.ApplyMappingsCommand.Execute(null);
            variables.Set("Value", 1);
            checkbox.IsChecked = true;
            Pump();
            Check(mapping.IsNotMapped && !mapping.IsMapped, "Not mapped checkbox updates the mapping");
            device.Receive("!value:2");
            Check(variables.Get<int>("Value") == 2, "unapplied ignore remains a draft");
            channel.ApplyMappingsCommand.Execute(null);
            var sent = device.Written.Count;
            device.Receive("!value:3");
            variables.Set("Value", 4);
            Check(variables.Get<int>("Value") == 4 && device.Written.Count == sent && channel.PendingComplexValues.Count == 0, "ignored messages do not update, send, or create reviews");
            Check(manager.Messages.Any(entry => entry.Message == "!value:3"), "ignored messages remain in the log");
            var saved = manager.SaveDocumentData();
            Check(saved.GetProperty("Channels")[0].GetProperty("Mappings")[0].GetProperty("IsNotMapped").GetBoolean(), "ignored state is saved");
            var copy = (CommunicationManagerViewModel)manager.Copy();
            Check(copy.Channels[0].Mappings.Single().IsNotMapped && copy.Channels[0].Mappings[0].SendUpdates && copy.Channels[0].Mappings[0].PropertyName == "Value", "copy retains ignore and original mapping settings");
            copy.StopRuntimeActivity();
            channel.StopCommand.Execute(null);
            channel.StartCommand.Execute(null);
            device.Receive("!value:5");
            Check(variables.Get<int>("Value") == 4 && device.Written.Count == sent, "ignore survives reconnect without an initial send");
            checkbox.IsChecked = false;
            channel.ApplyMappingsCommand.Execute(null);
            Check(device.Written.Last() == "!value:4", "reenabling an outgoing route sends the current value");
            device.Receive("!value:6");
            Check(variables.Get<int>("Value") == 6, "reenabled route receives values");
            device.Receive("!unknown:12");
            var review = channel.PendingComplexValues.Single();
            Pump();
            var ignoreButton = Descendants(view).OfType<Button>().Single(button => Equals(button.Content, "Not mapped") && ReferenceEquals(button.DataContext, review));
            var command = ignoreButton.Command ?? throw new InvalidOperationException("Review action is not bound.");
            Check(command.CanExecute(ignoreButton.CommandParameter), "review exposes an enabled Not mapped action");
            command.Execute(ignoreButton.CommandParameter);
            var ignored = channel.Mappings.Single(item => item.ExternalName == "unknown");
            Check(ignored.IsNotMapped && ignored.PropertyName == "" && channel.PendingComplexValues.Count == 0 && !variables.GetVariableNames().Contains("unknown"), "review creates an ignored row without a property");
            device.Receive("!unknown:13");
            Check(channel.PendingComplexValues.Count == 0 && !variables.GetVariableNames().Contains("unknown"), "reviewed ignore takes effect immediately");
            channel.Mappings[0].ExternalName = "draft";
            device.Receive("!other:99");
            channel.IgnoreComplexValueCommand.Execute(channel.PendingComplexValues.Single());
            device.Receive("!value:7");
            Check(variables.Get<int>("Value") == 7, "ignoring a review does not apply other draft edits");
            var savedReview = manager.SaveDocumentData();
            var restored = new CommunicationManagerViewModel(() => new RuntimeManager(variables, registry, new FakeSerialPort()), variables, new DirectMessageHistoryStore());
            restored.LoadDocumentData(savedReview);
            Check(restored.Channels[0].Mappings.Any(item => item.ExternalName == "unknown" && item.IsNotMapped && item.PropertyName == ""), "reviewed ignore restores");
            restored.Channels[0].StartCommand.Execute(null);
            Check(restored.Channels[0].IsRunning, "saved ignored rows need no property to reconnect");
            restored.StopRuntimeActivity();
            var legacy = JsonNode.Parse(savedReview.GetRawText())!;
            foreach (var item in legacy["Channels"]![0]!["Mappings"]!.AsArray()) item!.AsObject().Remove("IsNotMapped");
            using var legacyDoc = JsonDocument.Parse(legacy.ToJsonString());
            restored.LoadDocumentData(legacyDoc.RootElement);
            Check(restored.Channels[0].Mappings.All(item => !item.IsNotMapped), "older documents default to mapped");
            restored.StopRuntimeActivity();
            channel.Mappings[0].ExternalName = "value";
            channel.Mappings.Remove(ignored);
            channel.ApplyMappingsCommand.Execute(null);
            device.Receive("!unknown:15");
            Check(channel.PendingComplexValues.Any(item => item.ExternalName == "unknown"), "removing ignored row restores discovery");
            var pending = channel.PendingComplexValues.Single(item => item.ExternalName == "unknown");
            var draftIgnore = new CommunicationMappingViewModel("", "unknown") { IsNotMapped = true };
            channel.Mappings.Add(draftIgnore);
            channel.IgnoreComplexValueCommand.Execute(pending);
            Check(pending.Error.Contains("draft mapping"), "review does not overwrite an existing draft row");
            channel.ApplyMappingsCommand.Execute(null);
            Check(channel.PendingComplexValues.All(item => item.ExternalName != "unknown"), "applying ignored draft resolves pending review");
            device.Receive("!unknown:16");
            Check(!variables.GetVariableNames().Contains("unknown"), "applied ignored draft suppresses discovery");
            device.Receive("!dismissed:1");
            channel.DismissComplexValueCommand.Execute(channel.PendingComplexValues.Single());
            var dismissed = new CommunicationMappingViewModel("Value", "dismissed") { IsNotMapped = true };
            channel.Mappings.Add(dismissed);
            channel.ApplyMappingsCommand.Execute(null);
            Check(channel.Status == "Mappings applied.", "temporarily dismissed names can become persistently ignored");
            dismissed.IsNotMapped = false;
            channel.ApplyMappingsCommand.Execute(null);
            device.Receive("!dismissed:17");
            Check(variables.Get<int>("Value") == 17, "a persistent ignore can be reenabled without reconnecting");
        }
        finally
        {
            window.Close();
            manager.StopRuntimeActivity();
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
        public List<string> Written { get; } = [];
        public IReadOnlyList<string> GetPortNames() => ["test"];
        public void Open(string portName, int baudRate) { }
        public void Close() { }
        public void Dispose() { }
        public void WriteLine(string message) { Written.Add(message); MessageSent?.Invoke(this, new CommunicationMessageEventArgs(message)); }
        public void Receive(string message) => MessageReceived?.Invoke(this, new CommunicationMessageEventArgs(message));
    }
}
