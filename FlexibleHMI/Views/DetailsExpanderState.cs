using System.Windows;
using System.Windows.Controls;
using FlexibleHMI.Services;

namespace FlexibleHMI.Views;

/// <summary>Remembers expansion states by the displayed header within the details panel.</summary>
public static class DetailsExpanderState
{
    private static readonly DependencyProperty SettingsProperty = DependencyProperty.RegisterAttached(
        "Settings", typeof(IUserSettingsService), typeof(DetailsExpanderState),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits, OnSettingsChanged));

    private static readonly DependencyProperty InitializedProperty = DependencyProperty.RegisterAttached(
        "Initialized", typeof(bool), typeof(DetailsExpanderState), new PropertyMetadata(false));

    /// <summary>Enables state tracking for the descendants of a details view host.</summary>
    public static void SetSettings(DependencyObject element, IUserSettingsService settings) => element.SetValue(SettingsProperty, settings);

    private static void OnSettingsChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not Expander expander) return;
        expander.Loaded -= OnLoaded;
        expander.Unloaded -= OnUnloaded;
        expander.Expanded -= OnChanged;
        expander.Collapsed -= OnChanged;
        expander.SetValue(InitializedProperty, false);
        if (e.NewValue is not IUserSettingsService) return;
        expander.Loaded += OnLoaded;
        expander.Unloaded += OnUnloaded;
        expander.Expanded += OnChanged;
        expander.Collapsed += OnChanged;
        if (expander.IsLoaded) OnLoaded(expander, new RoutedEventArgs(FrameworkElement.LoadedEvent, expander));
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Expander expander || !ReferenceEquals(e.OriginalSource, expander)) return;
        expander.SetValue(InitializedProperty, false);
        if (expander.GetValue(SettingsProperty) is IUserSettingsService settings && HeaderText(expander.Header) is { } header &&
            settings.GetDetailsExpanderState(header) is bool expanded)
            expander.SetCurrentValue(Expander.IsExpandedProperty, expanded);
        expander.SetValue(InitializedProperty, true);
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is Expander expander && ReferenceEquals(e.OriginalSource, expander))
            expander.SetValue(InitializedProperty, false);
    }

    private static void OnChanged(object sender, RoutedEventArgs e)
    {
        if (sender is Expander expander && ReferenceEquals(e.OriginalSource, expander) &&
            (bool)expander.GetValue(InitializedProperty) &&
            expander.GetValue(SettingsProperty) is IUserSettingsService settings && HeaderText(expander.Header) is { } header)
            settings.SetDetailsExpanderState(header, expander.IsExpanded);
    }

    private static string? HeaderText(object? header)
    {
        string? text = header switch
        {
            string value => value,
            TextBlock block => block.Text,
            Panel panel => panel.Children.OfType<object>().Select(HeaderText).FirstOrDefault(value => value is not null),
            _ => null
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
