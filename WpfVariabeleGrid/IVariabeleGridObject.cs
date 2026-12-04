namespace WpfVariabeleGrid;
/// <summary>
/// Defines callbacks for customizing variabele discovery and editor lifecycle in the variabele grid.
/// </summary>
public interface IVariabeleGridObject
{
    /// <summary>
    /// Allows an object to modify its discovered variabeles before they are displayed.
    /// </summary>
    /// <param name="dataProvider">The provider describing the selected object.</param>
    /// <param name="properties">The mutable variabele list to finalize.</param>
    void FinalizeProperties(VariabeleGridDataProvider dataProvider, IList<VariabeleGridVariabele> properties);
    /// <summary>
    /// Offers the object an opportunity to display a custom editor for a variabele.
    /// </summary>
    /// <param name="variabele">The variabele being edited.</param>
    /// <param name="editor">The editor selected by the variabele grid, if any.</param>
    /// <param name="result">When handled, contains the editor result; null indicates no Boolean result.</param>
    /// <returns>true if the object handled the editor request; otherwise, false.</returns>
    bool TryShowEditor(VariabeleGridVariabele variabele, object? editor, out bool? result);
    /// <summary>
    /// Notifies the object that an editor has closed.
    /// </summary>
    /// <param name="variabele">The variabele whose editor closed.</param>
    /// <param name="editor">The editor instance that was shown, if any.</param>
    void EditorClosed(VariabeleGridVariabele variabele, object? editor);
}