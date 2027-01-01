using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// The logger factory of a host, put in place of the real one: keeps what every category writes, the web server and
/// the framework included, at the levels the versioned settings write.
/// </summary>
public sealed class RecordedLog : ILoggerFactory
{
    public record Entry(string Category, LogLevel Level, string Text, Exception? Exception)
    {
        /// <summary>The trace the entry was written in; the default when there was none.</summary>
        public ActivityTraceId Trace { get; } = Activity.Current?.TraceId ?? default;
    }

    // requests overlap, and an entry may be written after its client has the answer
    public ConcurrentQueue<Entry> Entries { get; } = [];

    // the warning of the HTTPS redirection is about the host of the test, once for each, and not about a request
    public ILogger CreateLogger(string categoryName) =>
        new Category(categoryName, categoryName.EndsWith("HttpsRedirectionMiddleware", StringComparison.Ordinal) ? [] : Entries);
    public void AddProvider(ILoggerProvider provider) { }
    public void Dispose() { }

    private sealed class Category(string name, ConcurrentQueue<Entry> entries) : ILogger
    {
        private readonly LogLevel _minimum = name.StartsWith("Microsoft", StringComparison.Ordinal) || name.StartsWith("System", StringComparison.Ordinal)
            ? LogLevel.Warning
            : LogLevel.Information;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= _minimum;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) entries.Enqueue(new Entry(name, logLevel, formatter(state, exception), exception));
        }
    }
}
