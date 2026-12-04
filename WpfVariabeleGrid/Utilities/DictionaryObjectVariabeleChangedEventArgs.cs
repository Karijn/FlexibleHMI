namespace WpfVariabeleGrid.Utilities;
/// <summary>
/// Provides details about a dictionary-backed variabele value change.
/// </summary>
public class DictionaryObjectVariabeleChangedEventArgs : PropertyChangedEventArgs
{
    /// <summary>
    /// Initializes a new instance of DictionaryObjectVariabeleChangedEventArgs.
    /// </summary>
    public DictionaryObjectVariabeleChangedEventArgs(string variabeleName, DictionaryObjectVariabele? existingVariabele, DictionaryObjectVariabele newVariabele)
        : base(variabeleName)
    {
        ArgumentNullException.ThrowIfNull(variabeleName);
        ArgumentNullException.ThrowIfNull(newVariabele);

        // existingVariabele may be null
        ExistingVariabele = existingVariabele;
        NewVariabele = newVariabele;
    }
    /// <summary>
    /// Gets the existing variabele.
    /// </summary>
    public DictionaryObjectVariabele? ExistingVariabele { get; }
    /// <summary>
    /// Gets the new variabele.
    /// </summary>
    public DictionaryObjectVariabele NewVariabele { get; }
}
