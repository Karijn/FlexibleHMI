namespace WpfVariabeleGrid.Utilities;
/// <summary>
/// Provides details about a proposed dictionary-backed variabele value change.
/// </summary>
public class DictionaryObjectVariabeleChangingEventArgs : PropertyChangingEventArgs
{
    /// <summary>
    /// Initializes a new instance of DictionaryObjectVariabeleChangingEventArgs.
    /// </summary>
    public DictionaryObjectVariabeleChangingEventArgs(string variabeleName, DictionaryObjectVariabele? existingVariabele, DictionaryObjectVariabele newVariabele)
        : base(variabeleName)
    {
        ArgumentNullException.ThrowIfNull(variabeleName);
        ArgumentNullException.ThrowIfNull(newVariabele);

        // existingVariabele may be null

        ExistingVariabele = existingVariabele;
        NewVariabele = newVariabele;
    }
    /// <summary>
    /// Gets or sets the existing variabele.
    /// </summary>
    public DictionaryObjectVariabele? ExistingVariabele { get; }
    /// <summary>
    /// Gets or sets the new variabele.
    /// </summary>
    public DictionaryObjectVariabele NewVariabele { get; }
    /// <summary>
    /// Gets or sets the cancel.
    /// </summary>
    public virtual bool Cancel { get; set; }
}
