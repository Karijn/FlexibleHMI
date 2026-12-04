namespace WpfVariabeleGrid.Utilities;
/// <summary>
/// Provides details about a dictionary-backed variabele value rollback.
/// </summary>
public class DictionaryObjectVariabeleRollbackEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of DictionaryObjectVariabeleRollbackEventArgs.
    /// </summary>
    public DictionaryObjectVariabeleRollbackEventArgs(string variabeleName, DictionaryObjectVariabele? existingVariabele, object? invalidValue)
    {
        ArgumentNullException.ThrowIfNull(variabeleName);

        // existingVariabele may be null

        VariabeleName = variabeleName;
        ExistingVariabele = existingVariabele;
        InvalidValue = invalidValue;
    }
    /// <summary>
    /// Gets the variabele name.
    /// </summary>
    public string VariabeleName { get; }
    /// <summary>
    /// Gets the existing variabele.
    /// </summary>
    public DictionaryObjectVariabele? ExistingVariabele { get; }
    /// <summary>
    /// Gets the invalid value.
    /// </summary>
    public object? InvalidValue { get; }
}
