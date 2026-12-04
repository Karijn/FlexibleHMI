namespace WpfVariabeleGrid;
/// <summary>
/// Provides the variabele and optional context associated with a variabele-grid event.
/// </summary>
public class VariabeleGridEventArgs(VariabeleGridVariabele variabele, object? context = null) : CancelEventArgs
{
    /// <summary>
    /// Gets or sets the variabele.
    /// </summary>
    public VariabeleGridVariabele Variabele { get; } = variabele;
    /// <summary>
    /// Gets or sets the context.
    /// </summary>
    public object? Context { get; set; } = context;
}