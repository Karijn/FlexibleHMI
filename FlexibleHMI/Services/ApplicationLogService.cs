using System.Collections.ObjectModel;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;

namespace FlexibleHMI.Services;

public sealed class ApplicationLogService : IApplicationLog
{
    private const int MaximumEntries = 2000;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly ObservableCollection<ApplicationLogEntry> _entries = [];

    public ApplicationLogService() => Entries = new ReadOnlyObservableCollection<ApplicationLogEntry>(_entries);

    public ReadOnlyObservableCollection<ApplicationLogEntry> Entries { get; }

    public void Write(ApplicationLogLevel level, string source, string message, Exception? exception = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(message);
        if (!Enum.IsDefined(level)) throw new ArgumentOutOfRangeException(nameof(level));

        var entry = new ApplicationLogEntry(DateTime.Now, level, source, message, exception?.ToString());
        if (_dispatcher.CheckAccess()) Append(entry);
        else _dispatcher.BeginInvoke(new Action(() => Append(entry)));
    }

    public void Clear()
    {
        if (_dispatcher.CheckAccess()) _entries.Clear();
        else _dispatcher.BeginInvoke(new Action(_entries.Clear));
    }

    private void Append(ApplicationLogEntry entry)
    {
        _entries.Add(entry);
        while (_entries.Count > MaximumEntries) _entries.RemoveAt(0);
    }
}
