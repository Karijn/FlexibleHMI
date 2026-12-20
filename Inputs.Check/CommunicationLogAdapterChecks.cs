using System.Windows;
using CommunicationManager.Interfaces;
using CommunicationManager.UI;
using CommunicationManager.ViewModels;
using VariabeleManager;
using Runtime = CommunicationManager.CommunicationManager;

internal static class CommunicationLogAdapterChecks
{
    public static void Run()
    {
        var variables = new VariableHandler();
        var manager = new CommunicationManagerViewModel(() => new Runtime(variables, new StructTypeRegistry(variables), new FakeSerial()), variables, new DirectMessageHistoryStore());
        var view = new CommunicationLogView { DataContext = manager };
        var window = new Window { Content = view, Width = 900, Height = 600, ShowInTaskbar = false };
        window.Show();
        try
        {
            var incoming = new CommunicationLogEntry(DateTime.Now, "test", "Incoming", "!value:1");
            var outgoing = new CommunicationLogEntry(DateTime.Now, "test", "Outgoing", "!value:2");
            manager.Messages.Add(incoming); manager.Messages.Add(outgoing);
            Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Count() == 2, "WPF log displays entries");
            manager.MessageNameFilters.Single(filter => filter.Direction == "Incoming").IsChecked = false;
            Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Single() == outgoing, "WPF log refreshes after filter changes");
            manager.DeselectAllMessageNamesCommand.Execute(null);
            Check(!manager.FilteredMessages.Cast<CommunicationLogEntry>().Any() && manager.SelectedMessages == "No items", "WPF log deselects all");
            manager.SelectAllMessageNamesCommand.Execute(null);
            Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Count() == 2, "WPF log selects all");
            manager.SelectedMessageTypeFilter = "Outgoing";
            Check(manager.FilteredMessages.Cast<CommunicationLogEntry>().Single() == outgoing, "WPF direction filter applies");
            int notifications = 0;
            manager.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(manager.SelectedMessageTypeFilter)) notifications++; };
            manager.Log.SelectedMessageTypeFilter = "Incoming";
            Check(notifications == 1 && manager.SelectedMessageTypeFilter == "Incoming" && manager.FilteredMessages.Cast<CommunicationLogEntry>().Single() == incoming, "portable filter changes notify the WPF adapter");
        }
        finally { window.Close(); manager.StopRuntimeActivity(); }
    }

    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private sealed class FakeSerial : ISerialPortDevice
    {
        public event EventHandler<CommunicationMessageEventArgs>? MessageReceived { add { } remove { } }
        public event EventHandler<CommunicationMessageEventArgs>? MessageSent { add { } remove { } }
        public event EventHandler<CommunicationErrorEventArgs>? ErrorOccurred { add { } remove { } }
        public IReadOnlyList<string> GetPortNames() => [];
        public void Open(string portName, int baudRate) { }
        public void Close() { }
        public void WriteLine(string message) { }
        public void Dispose() { }
    }
}
