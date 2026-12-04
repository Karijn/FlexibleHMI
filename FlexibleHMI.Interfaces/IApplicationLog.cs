using System.Collections.ObjectModel;

namespace FlexibleHMI.Interfaces;

public enum ApplicationLogLevel { Information, Warning, Error }

public sealed record ApplicationLogEntry(DateTime Timestamp, ApplicationLogLevel Level, string Source, string Message, string? ExceptionDetails);

public interface IApplicationLog
{
    ReadOnlyObservableCollection<ApplicationLogEntry> Entries { get; }
    void Write(ApplicationLogLevel level, string source, string message, Exception? exception = null);
    void Clear();
}
