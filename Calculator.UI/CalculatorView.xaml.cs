using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace Calculator.UI;

/// <summary>
/// WPF view for <see cref="CalculatorViewModel"/>. The host supplies the view model as its data context.
/// </summary>
public partial class CalculatorView : UserControl
{
    private TextBox? _lastExpressionEditor;
    private double _expandedHelpHeight = 180;
    private double _expandedPropertiesWidth = 220;

    /// <summary>Initializes the calculator view and its XAML bindings.</summary>
    public CalculatorView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => { _lastExpressionEditor = null; InsertionStatus.Text = ""; };
    }

    private void Help_Expanded(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, HelpExpander)) return;
        HelpRow.MinHeight = 55;
        UpdateHelpMaximum();
        HelpRow.Height = new GridLength(_expandedHelpHeight);
    }

    private void Help_Collapsed(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, HelpExpander)) return;
        if (HelpRow.ActualHeight > 0) _expandedHelpHeight = HelpRow.ActualHeight;
        CalculationsRow.Height = new GridLength(1, GridUnitType.Star);
        HelpRow.MinHeight = 0;
        HelpRow.MaxHeight = double.PositiveInfinity;
        HelpRow.Height = GridLength.Auto;
    }

    private void CalculatorLayout_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (HelpExpander.IsExpanded) UpdateHelpMaximum();
    }

    private void UpdateHelpMaximum()
    {
        HelpRow.MaxHeight = Math.Max(HelpRow.MinHeight, CalculatorLayout.ActualHeight - ToolbarRow.ActualHeight - CalculationsRow.MinHeight - HelpSplitter.Height);
    }

    private void Properties_Expanded(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, PropertiesExpander)) return;
        PropertiesColumn.MinWidth = 130;
        UpdatePropertiesMaximum();
        PropertiesColumn.Width = new GridLength(_expandedPropertiesWidth);
    }

    private void Properties_Collapsed(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, PropertiesExpander)) return;
        if (PropertiesColumn.ActualWidth > 0) _expandedPropertiesWidth = PropertiesColumn.ActualWidth;
        CalculationsColumn.Width = new GridLength(1, GridUnitType.Star);
        PropertiesColumn.MinWidth = 0;
        PropertiesColumn.MaxWidth = double.PositiveInfinity;
        PropertiesColumn.Width = GridLength.Auto;
    }

    private void ContentLayout_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (PropertiesExpander.IsExpanded) UpdatePropertiesMaximum();
    }

    private void UpdatePropertiesMaximum() => PropertiesColumn.MaxWidth = Math.Max(PropertiesColumn.MinWidth,
        ContentLayout.ActualWidth - CalculationsColumn.MinWidth - PropertiesSplitter.Width);

    private void Properties_Filter(object sender, FilterEventArgs e)
    {
        string filter = PropertyFilter?.Text.Trim() ?? "";
        e.Accepted = e.Item is string name && name.Contains(filter, StringComparison.CurrentCultureIgnoreCase);
    }

    private void PropertyFilter_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (Resources["FilteredProperties"] is CollectionViewSource source) source.View?.Refresh();
    }

    private void Expression_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        _lastExpressionEditor = (TextBox)sender;
        InsertionStatus.Text = "";
    }

    private void Property_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not ListBoxItem { DataContext: string reference } || DataContext is not CalculatorViewModel model) return;
        var editor = _lastExpressionEditor;
        if (editor is null || !editor.IsLoaded || editor.DataContext is not CalculatorCalculationViewModel calculation || !model.Calculations.Contains(calculation))
            editor = FindExpressionEditor(CalculationsList);
        if (editor is null)
        {
            InsertionStatus.Text = "Add a calculation and select its expression before inserting a property.";
            return;
        }

        int start = editor.SelectionStart;
        editor.SelectedText = reference;
        editor.Focus();
        editor.Select(start + reference.Length, 0);
        _lastExpressionEditor = editor;
        InsertionStatus.Text = "";
        e.Handled = true;
    }

    private static TextBox? FindExpressionEditor(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TextBox editor && editor.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Expression") return editor;
            if (FindExpressionEditor(child) is { } nested) return nested;
        }
        return null;
    }
}
