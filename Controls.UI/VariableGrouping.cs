using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using VariabeleManager.Interfaces;

namespace Controls.UI;

/// <summary>Groups a combo box's variable names while retaining the original items as selections.</summary>
public static class VariableGrouping
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.RegisterAttached(
        "Source", typeof(IEnumerable), typeof(VariableGrouping), new PropertyMetadata(null, OnSourceChanged));

    public static void SetSource(DependencyObject element, IEnumerable? value) => element.SetValue(SourceProperty, value);
    public static IEnumerable? GetSource(DependencyObject element) => (IEnumerable?)element.GetValue(SourceProperty);

    private static void OnSourceChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (element is not ComboBox combo) throw new InvalidOperationException("VariableGrouping.Source requires a ComboBox.");
        if (args.NewValue is not IEnumerable source)
        {
            combo.ItemsSource = null;
            return;
        }

        var view = new CollectionViewSource { Source = source };
        view.GroupDescriptions.Add(new PropertyGroupDescription(null, new GroupConverter()));
        combo.ItemsSource = view.View;
        if (combo.GroupStyle.Count == 0)
        {
            var header = new FrameworkElementFactory(typeof(TextBlock));
            header.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            header.SetValue(TextBlock.MarginProperty, new Thickness(5, 3, 5, 1));
            header.SetBinding(TextBlock.TextProperty, new Binding("Name.Label"));
            combo.GroupStyle.Add(new GroupStyle { HeaderTemplate = new DataTemplate { VisualTree = header } });
        }
        if (combo.ItemContainerStyle is null)
        {
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new Binding { Converter = new DisplayNameConverter() });
            var style = new Style(typeof(ComboBoxItem));
            style.Setters.Add(new Setter(ContentControl.ContentTemplateProperty, new DataTemplate { VisualTree = text }));
            combo.ItemContainerStyle = style;
        }
    }

    private sealed record GroupKey(string Prefix)
    {
        public string Label => Prefix.Length == 0 ? "Ungrouped" : Prefix;
    }

    internal interface IVariableNameOption
    {
        string Name { get; }
        string GroupedDisplayName { get; }
    }

    private sealed class DisplayNameConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
        {
            string name => VariableNameGrouping.GetDisplayName(name),
            IVariableNameOption option => option.GroupedDisplayName,
            _ => throw new InvalidOperationException("A variable group item must have a variable name.")
        };

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    private sealed class GroupConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var name = value switch
            {
                string text => text,
                IVariableNameOption option => option.Name,
                _ => throw new InvalidOperationException("A variable group item must have a variable name.")
            };
            return new GroupKey(VariableNameGrouping.GetGroup(name));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
