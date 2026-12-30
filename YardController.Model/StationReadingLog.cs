using Microsoft.Extensions.Logging;

namespace Tellurian.Trains.YardController.Model;

/// <summary>
/// Stands in for the parser's logger during one reading, so that every warning the parser logs is
/// also kept as a diagnostic, with the line being read. Passes each on with its line number.
/// </summary>
internal sealed partial class StationReadingLog(ILogger logger) : ILogger
{
    private readonly List<StationDiagnostic> _diagnostics = [];
    private readonly Dictionary<object, int> _lineNumbers = new(ReferenceEqualityComparer.Instance);

    public int? CurrentLine { get; set; }

    public IReadOnlyList<StationDiagnostic> Diagnostics => _diagnostics;
    public IReadOnlyDictionary<object, int> LineNumbers => _lineNumbers;

    public void SetLine(object item, int lineNumber) => _lineNumbers[item] = lineNumber;

    /// <summary>Makes the line of the object the current one, for a check made after all lines are read.</summary>
    public void GoTo(object item) => CurrentLine = LineOf(item);

    public void Replaced(object item, object replacement)
    {
        if (LineOf(item) is { } lineNumber) SetLine(replacement, lineNumber);
    }

    public void AddError(string message) =>
        _diagnostics.Add(new StationDiagnostic(StationDiagnosticSeverity.Error, message, CurrentLine));

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => logger.BeginScope(state);

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;

        var message = formatter(state, exception);
        var coordinate = (state as IEnumerable<KeyValuePair<string, object?>>)?
            .Select(parameter => parameter.Value)
            .OfType<GridCoordinate>()
            .Select(value => (GridCoordinate?)value)
            .FirstOrDefault();
        var severity = logLevel >= LogLevel.Error ? StationDiagnosticSeverity.Error : StationDiagnosticSeverity.Warning;
        _diagnostics.Add(new StationDiagnostic(severity, message, CurrentLine, coordinate));

        if (CurrentLine is { } line) LogProblemAtLine(logger, logLevel, line, message);
        else LogProblem(logger, logLevel, message);
    }

    private int? LineOf(object item) => _lineNumbers.TryGetValue(item, out var number) ? number : null;

    [LoggerMessage(Message = "Line {Line}: {Problem}")]
    private static partial void LogProblemAtLine(ILogger logger, LogLevel level, int line, string problem);

    [LoggerMessage(Message = "{Problem}")]
    private static partial void LogProblem(ILogger logger, LogLevel level, string problem);
}
