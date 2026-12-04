namespace WpfVariabeleGrid;
/// <summary>
/// Defines an editor that receives the variabele and parameter it is editing.
/// </summary>
public interface IVariabeleGridEditor
{
    /// <summary>
    /// Sets the variabele and optional parameter that the editor should edit.
    /// </summary>
    /// <param name="property">The variabele to edit.</param>
    /// <param name="parameter">The editor parameter, if specified.</param>
    /// <returns>true if the editor accepts the context; otherwise, false.</returns>
    bool SetContext(VariabeleGridVariabele variabele, object? parameter);
}