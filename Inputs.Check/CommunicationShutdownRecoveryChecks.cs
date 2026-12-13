using CommunicationManager.Interfaces;
using CommunicationManager.UI;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using VariabeleManager;
using RuntimeManager = CommunicationManager.CommunicationManager;

internal static class CommunicationShutdownRecoveryChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("Connect", true);
        var device = new FakeSerialPort();
        var manager = new CommunicationManagerViewModel(() => new RuntimeManager(variables, new StructTypeRegistry(variables), device), variables, new DirectMessageHistoryStore());
        manager.Channels[0].PortName = "test";
        manager.Channels[0].ConnectionControlPropertyName = "Connect";
        manager.OnDocumentItemReattached();
        var services = new ServiceCollection();
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        foreach (var kind in kinds) services.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Node((string)key!));
        using var provider = services.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var window = new MainWindowViewModel(
            DispatchProxy.Create<IConfirmationService, Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, Fake<IThemeService>>(),
            DispatchProxy.Create<ITreeDocumentService, Fake<ITreeDocumentService>>(),
            new EmptyTreeDocumentVariabeles(),
            DispatchProxy.Create<IUserSettingsService, Fake<IUserSettingsService>>(), creators);
        window.RootItems.Add(manager);
        window.RootItems.Add(new FailingNode());
        try
        {
            Check(manager.Channels[0].IsRunning, "bound connection starts before shutdown");
            Check(!window.StopDocumentRuntimeActivity(), "another item can block document shutdown");
            Check(manager.Channels[0].IsRunning && device.Opens == 2, "failed document shutdown reactivates bound connections");
        }
        finally
        {
            manager.StopRuntimeActivity();
        }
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
            if (method.Name == "Confirm") return true;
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

    private sealed class FailingNode : TreeItemNode
    {
        public override string Kind => "failure";
        public override int MaxChildren => 0;
        public override string ChildRule => "No children";
        public override TreeItemNode Copy() => Copy(new FailingNode());
        public override void StopRuntimeActivity() => throw new IOException("Simulated shutdown failure");
    }

    private sealed class FakeSerialPort : ISerialPortDevice
    {
        public event EventHandler<CommunicationMessageEventArgs>? MessageReceived { add { } remove { } }
        public event EventHandler<CommunicationMessageEventArgs>? MessageSent { add { } remove { } }
        public event EventHandler<CommunicationErrorEventArgs>? ErrorOccurred { add { } remove { } }
        public int Opens { get; private set; }
        public IReadOnlyList<string> GetPortNames() => ["test"];
        public void Open(string portName, int baudRate) => Opens++;
        public void Close() { }
        public void Dispose() { }
        public void WriteLine(string message) { }
    }
}
