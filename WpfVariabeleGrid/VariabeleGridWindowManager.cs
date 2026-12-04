namespace WpfVariabeleGrid;
/// <summary>
/// Provides attached options for variabele-grid editor windows.
/// </summary>
public class VariabeleGridWindowManager
{
    /// <summary>
    /// Identifies the attached dependency property containing variabele-grid window options.
    /// </summary>
    public static readonly DependencyProperty OptionsProperty =
        DependencyProperty.RegisterAttached("Options", typeof(VariabeleGridWindowOptions), typeof(VariabeleGridWindowManager), new PropertyMetadata(VariabeleGridWindowOptions.None, (d, e) => { }));

    /// <summary>
    /// Gets the options attached to a dependency object.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public static VariabeleGridWindowOptions GetOptions(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (VariabeleGridWindowOptions)element.GetValue(OptionsProperty);
    }
    /// <summary>
    /// Sets the options attached to a dependency object.
    /// </summary>
    public static void SetOptions(DependencyObject element, VariabeleGridWindowOptions value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(OptionsProperty, value);
    }
}