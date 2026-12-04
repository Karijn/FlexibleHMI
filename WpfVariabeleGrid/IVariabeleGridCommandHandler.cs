namespace WpfVariabeleGrid;
/// <summary>
/// Handles routed command availability and execution for a variabele value.
/// </summary>
public interface IVariabeleGridCommandHandler
{
    /// <summary>
    /// Determines whether the routed command can execute for the variabele value.
    /// </summary>
    /// <param name="property">The variabele whose value is handling the command.</param>
    /// <param name="sender">The command source.</param>
    /// <param name="e">The routed command event arguments to update.</param>
    void CanExecute(VariabeleGridVariabele property, object? sender, CanExecuteRoutedEventArgs e);
    /// <summary>
    /// Handles execution of a routed command for the variabele value.
    /// </summary>
    /// <param name="property">The variabele whose value is handling the command.</param>
    /// <param name="sender">The command source.</param>
    /// <param name="e">The routed command event arguments.</param>
    void Executed(VariabeleGridVariabele property, object? sender, ExecutedRoutedEventArgs e);
}