using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace MotorcycleRental.UnitTests.Support;

internal sealed class RecordingLogger<T> : ILogger<T>
{
    /// <summary>The text of an entry never holds the stack: a test about it reads the exception.</summary>
    public List<(string Text, Exception? Exception, LogLevel Level, string Template)> Entries { get; } = [];
    public List<string> Lines => Entries.ConvertAll(e => e.Text);
    /// <summary>The trace each entry was written in, in the order of the entries.</summary>
    public List<ActivityTraceId?> Traces { get; } = [];
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (Entries)
        {
            Traces.Add(Activity.Current?.TraceId);
            Entries.Add((formatter(state, exception), exception, logLevel,
                // the template is the last value of the state, with a placeholder or without one
                (string)((IReadOnlyList<KeyValuePair<string, object?>>)state!)[^1].Value!));
        }
    }
}
