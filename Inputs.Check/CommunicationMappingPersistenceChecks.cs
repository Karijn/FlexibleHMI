using CommunicationManager.Interfaces;
using CommunicationManager.UI;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Threading;
using VariabeleManager;
using RuntimeManager = CommunicationManager.CommunicationManager;

internal static class CommunicationMappingPersistenceChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        var devices = new List<FakeSerialPort>();
        CommunicationManagerViewModel CreateManager() => new(() =>
        {
            var device = new FakeSerialPort();
            devices.Add(device);
            return new RuntimeManager(variables, registry, device);
        }, variables, new DirectMessageHistoryStore());

        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        var services = new ServiceCollection();
        foreach (var kind in kinds)
        {
            if (kind == "communicationManager") services.AddKeyedTransient<TreeItemNode>(kind, (_, _) => CreateManager());
            else services.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Node((string)key!));
        }
        using var provider = services.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var documentService = new TreeDocumentService(creators, new EmptyTreeDocumentVariabeles());
        var path = Path.GetTempFileName();
        var initial = CreateManager();
        initial.Channels[0].PortName = "one";
        initial.Channels[0].Mappings.Add(new CommunicationMappingViewModel("Initial", "initial"));
        documentService.Save([initial], path, false, new DocumentSizeSettings(800, 600, null, null));
        initial.StopRuntimeActivity();
        var window = new MainWindowViewModel(
            DispatchProxy.Create<IConfirmationService, Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, Fake<IThemeService>>(), documentService,
            new EmptyTreeDocumentVariabeles(), DispatchProxy.Create<IUserSettingsService, Fake<IUserSettingsService>>(), creators);
        try
        {
            window.OpenRecentFileCommand.Execute(path);
            var manager = window.RootItems.OfType<CommunicationManagerViewModel>().Single();
            var channel = manager.Channels[0];
            Check(!window.IsDirty && channel.Mappings.Single().ExternalName == "initial", "existing document loads with its mapping and is clean");
            var changes = 0;
            manager.DocumentDataChanged += (_, _) => changes++;
            var mapping = channel.Mappings[0];
            mapping.PropertyName = "Property";
            Check(window.IsDirty && changes == 1, "editing a mapping marks the document dirty");
            mapping.ExternalName = "wire";
            mapping.SendUpdates = true;
            mapping.ArrayMapping = new ArrayStructMappingViewModel([new CommunicationArrayFieldMapping("X", 0), new CommunicationArrayFieldMapping("Y", 1)], true);
            var array = mapping.ArrayMapping;
            array.Fields[0].Index = "2";
            array.SendAsArray = false;
            array.Fields.Add(new ArrayStructFieldViewModel("Z", 3));
            array.Fields.RemoveAt(1);
            Check(changes == 8, "all mapping and nested array edits notify document changes");
            WaitFor(() => !window.IsDirty, "mapping edits auto-save");
            var loaded = documentService.Load(path).Items.OfType<CommunicationManagerViewModel>().Single();
            var saved = loaded.Channels[0].Mappings.Single();
            Check(saved.PropertyName == "Property" && saved.ExternalName == "wire" && saved.SendUpdates && saved.ArrayMapping is not null &&
                  !saved.ArrayMapping.SendAsArray && saved.ArrayMapping.Fields.Select(field => (field.FieldName, field.Index)).SequenceEqual([("X", "2"), ("Z", "3")]), "auto-saved file restores the complete mapping");
            loaded.StopRuntimeActivity();
            channel.Mappings.Remove(mapping);
            Check(window.IsDirty, "removing a mapping marks the document dirty");
            var afterRemoval = changes;
            mapping.ExternalName = "detached";
            array.Fields[0].Index = "9";
            Check(changes == afterRemoval, "removed mappings and array fields no longer notify the document");
            channel.Mappings.Add(mapping);
            channel.Mappings.Clear();
            var afterClear = changes;
            mapping.SendUpdates = false;
            Check(changes == afterClear, "clearing the mapping collection detaches handlers");
            manager.AddChannelCommand.Execute(null);
            var second = manager.Channels[1];
            var secondDevice = devices.Last();
            second.PortName = "two";
            second.Mappings.Add(new CommunicationMappingViewModel("Other", "other"));
            WaitFor(() => !window.IsDirty, "multiple connections auto-save");
            var reloaded = documentService.Load(path).Items.OfType<CommunicationManagerViewModel>().Single();
            Check(reloaded.Channels.Count == 2 && reloaded.Channels[0].Mappings.Count == 0 && reloaded.Channels[1].PortName == "two" && reloaded.Channels[1].Mappings.Single().PropertyName == "Other", "mapping removal and per-connection mappings survive a file round trip");
            reloaded.StopRuntimeActivity();
            variables.Set("Other", 0);
            second.StartCommand.Execute(null);
            second.Mappings[0].ExternalName = "edited";
            secondDevice.Receive("!other:5");
            Check(variables.Get<int>("Other") == 5 && window.IsDirty, "connected mapping edits remain drafts and mark the document dirty");
            WaitFor(() => !window.IsDirty, "unapplied mapping edits auto-save");
            var draft = documentService.Load(path).Items.OfType<CommunicationManagerViewModel>().Single();
            Check(draft.Channels[1].Mappings[0].ExternalName == "edited", "unapplied mapping edits survive reopening");
            draft.StopRuntimeActivity();
            secondDevice.Receive("!NewValue:42");
            Pump();
            second.AcceptComplexValueCommand.Execute(second.PendingComplexValues.Single());
            Check(window.IsDirty && second.Mappings.Any(item => item.ExternalName == "NewValue"), "approved discoveries mark mappings dirty");
            WaitFor(() => !window.IsDirty, "discovered mapping auto-saves");
            var discovered = documentService.Load(path).Items.OfType<CommunicationManagerViewModel>().Single();
            Check(discovered.Channels[1].Mappings.Any(item => item.ExternalName == "NewValue" && item.PropertyName == "NewValue"), "discovered mapping persists in the document");
            discovered.StopRuntimeActivity();
            secondDevice.Receive("!Unused:3");
            second.IgnoreComplexValueCommand.Execute(second.PendingComplexValues.Single());
            Check(window.IsDirty, "ignoring a reviewed name marks the document dirty");
            WaitFor(() => !window.IsDirty, "ignored name auto-saves");
            var ignored = documentService.Load(path).Items.OfType<CommunicationManagerViewModel>().Single();
            Check(ignored.Channels[1].Mappings.Any(item => item.ExternalName == "Unused" && item.IsNotMapped && item.PropertyName == ""), "ignored name survives saving and reopening a document");
            ignored.StopRuntimeActivity();
        }
        finally
        {
            window.StopDocumentRuntimeActivity();
            File.Delete(path);
        }
    }

    private static void WaitFor(Func<bool> condition, string message)
    {
        var deadline = DateTime.UtcNow.AddSeconds(6);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }
        Check(condition(), message);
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

    public class Fake<T> : DispatchProxy where T : class
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == "get_RecentFiles") return Array.Empty<string>();
            if (method.Name == "get_AutoSave" || method.Name == "Confirm") return true;
            if (method.ReturnType == typeof(void)) return null;
            return method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null;
        }
    }

    private sealed class Node(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => 0;
        public override string ChildRule => "No children";
        public override TreeItemNode Copy() => Copy(new Node(kind));
    }

    private sealed class FakeSerialPort : ISerialPortDevice
    {
        public event EventHandler<CommunicationMessageEventArgs>? MessageReceived;
        public event EventHandler<CommunicationMessageEventArgs>? MessageSent { add { } remove { } }
        public event EventHandler<CommunicationErrorEventArgs>? ErrorOccurred { add { } remove { } }
        public IReadOnlyList<string> GetPortNames() => ["test"];
        public void Open(string portName, int baudRate) { }
        public void Close() { }
        public void Dispose() { }
        public void WriteLine(string message) { }
        public void Receive(string message) => MessageReceived?.Invoke(this, new CommunicationMessageEventArgs(message));
    }
}
