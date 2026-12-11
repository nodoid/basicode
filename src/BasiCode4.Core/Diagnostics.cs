namespace BasiCode4.Core;

public enum DiagnosticSeverity
{
    Warning,
    Error,
}

public sealed record Diagnostic(DiagnosticSeverity Severity, string Code, string Message, int LineNumber = 0, int Column = 0)
{
    public override string ToString()
    {
        var location = LineNumber > 0
            ? $"{LineNumber}:{(Column > 0 ? Column : 1)}: "
            : string.Empty;
        var severity = Severity == DiagnosticSeverity.Error ? "error" : "warning";
        return $"{location}{severity} {Code}: {Message}";
    }
}

public sealed class DiagnosticBag
{
    private readonly List<Diagnostic> _items = [];

    public IReadOnlyList<Diagnostic> Items => _items;

    public bool HasErrors => _items.Exists(d => d.Severity == DiagnosticSeverity.Error);

    public void Error(string code, string message, int lineNumber = 0, int column = 0) =>
        _items.Add(new Diagnostic(DiagnosticSeverity.Error, code, message, lineNumber, column));

    public void Warning(string code, string message, int lineNumber = 0, int column = 0) =>
        _items.Add(new Diagnostic(DiagnosticSeverity.Warning, code, message, lineNumber, column));

    public void Add(Diagnostic diagnostic) => _items.Add(diagnostic);

    public void AddRange(IEnumerable<Diagnostic> diagnostics) => _items.AddRange(diagnostics);
}
