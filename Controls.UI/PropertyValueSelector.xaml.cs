using VariabeleManager.Interfaces;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace Controls.UI;

/// <summary>Chooses a typed property or edits a direct scalar value.</summary>
public partial class PropertyValueSelector : UserControl
{
    public static readonly DependencyProperty VariablesProperty = DependencyProperty.Register(
        nameof(Variables), typeof(IVariableHandler), typeof(PropertyValueSelector),
        new PropertyMetadata(null, OnVariablesChanged));

    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(VariabeleValueKind), typeof(PropertyValueSelector),
        new PropertyMetadata(VariabeleValueKind.Number, OnSelectionInputsChanged),
        value => Enum.IsDefined((VariabeleValueKind)value));

    public static readonly DependencyProperty PropertyNameProperty = DependencyProperty.Register(
        nameof(PropertyName), typeof(string), typeof(PropertyValueSelector),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectionInputsChanged));

    public static readonly DependencyProperty LiteralValueProperty = DependencyProperty.Register(
        nameof(LiteralValue), typeof(string), typeof(PropertyValueSelector),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnLiteralChanged));

    public static readonly DependencyProperty CommitTextOnLostFocusProperty = DependencyProperty.Register(
        nameof(CommitTextOnLostFocus), typeof(bool), typeof(PropertyValueSelector), new PropertyMetadata(false));

    public static readonly DependencyProperty HideDirectEditorProperty = DependencyProperty.Register(
        nameof(HideDirectEditor), typeof(bool), typeof(PropertyValueSelector), new PropertyMetadata(false, OnSelectionInputsChanged));

    private static readonly DependencyPropertyKey StatusPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(Status), typeof(string), typeof(PropertyValueSelector), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty StatusProperty = StatusPropertyKey.DependencyProperty;

    private static readonly DependencyPropertyKey IsValidPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsValid), typeof(bool), typeof(PropertyValueSelector), new PropertyMetadata(false));
    public static readonly DependencyProperty IsValidProperty = IsValidPropertyKey.DependencyProperty;

    private IVariableHandler? _subscribedVariables;
    private bool _refreshing;
    private bool _textPending;

    public PropertyValueSelector()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        Refresh();
    }

    /// <summary>The property store supplying selectable names.</summary>
    public IVariableHandler? Variables { get => (IVariableHandler?)GetValue(VariablesProperty); set => SetValue(VariablesProperty, value); }
    /// <summary>The permitted property and literal kind.</summary>
    public VariabeleValueKind Kind { get => (VariabeleValueKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    /// <summary>The selected property name; null or empty selects the direct value.</summary>
    public string? PropertyName { get => (string?)GetValue(PropertyNameProperty); set => SetValue(PropertyNameProperty, value); }
    /// <summary>The direct value as text, retained while a property is selected.</summary>
    public string? LiteralValue { get => (string?)GetValue(LiteralValueProperty); set => SetValue(LiteralValueProperty, value); }
    /// <summary>Whether to commit text edits on focus loss instead of on each change.</summary>
    public bool CommitTextOnLostFocus { get => (bool)GetValue(CommitTextOnLostFocusProperty); set => SetValue(CommitTextOnLostFocusProperty, value); }
    /// <summary>Hides the built-in direct editor when the consumer supplies a separate editor.</summary>
    public bool HideDirectEditor { get => (bool)GetValue(HideDirectEditorProperty); set => SetValue(HideDirectEditorProperty, value); }
    /// <summary>The current validation message, or an empty string when valid.</summary>
    public string Status => (string)GetValue(StatusProperty);
    /// <summary>Whether the selected property exists with the requested kind, or the direct value parses.</summary>
    public bool IsValid => (bool)GetValue(IsValidProperty);

    private static void OnVariablesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (PropertyValueSelector)d;
        control.Subscribe();
        control.Refresh();
    }

    private static void OnSelectionInputsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((PropertyValueSelector)d).Refresh();
    private static void OnLiteralChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((PropertyValueSelector)d).UpdateStatus();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Subscribe();
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_subscribedVariables is not null) _subscribedVariables.VariableChanged -= OnVariableChanged;
        _subscribedVariables = null;
    }

    private void Subscribe()
    {
        if (_subscribedVariables is not null) _subscribedVariables.VariableChanged -= OnVariableChanged;
        _subscribedVariables = IsLoaded ? Variables : null;
        if (_subscribedVariables is not null) _subscribedVariables.VariableChanged += OnVariableChanged;
    }

    private void OnVariableChanged(object? sender, VariableChanged e)
    {
        if (e.OldValue is not null && e.NewValue is not null && e.OldValue.GetType() == e.NewValue.GetType() && e.OldValue is not StructValue) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (IsLoaded && ReferenceEquals(sender, _subscribedVariables)) Refresh();
        });
    }

    private IEnumerable<string> GetNames(IVariableHandler variables) => Kind switch
    {
        VariabeleValueKind.Number => VariabeleBinding.GetNames<int>(variables).Concat(VariabeleBinding.GetNames<double>(variables)),
        VariabeleValueKind.NumberOrBoolean => VariabeleBinding.GetNames<int>(variables).Concat(VariabeleBinding.GetNames<double>(variables)).Concat(VariabeleBinding.GetNames<bool>(variables)),
        VariabeleValueKind.Integer => VariabeleBinding.GetNames<int>(variables),
        VariabeleValueKind.Double => VariabeleBinding.GetNames<double>(variables),
        VariabeleValueKind.Boolean => VariabeleBinding.GetNames<bool>(variables),
        VariabeleValueKind.String => VariabeleBinding.GetNames<string>(variables),
        VariabeleValueKind.DateTime => VariabeleBinding.GetNames<DateTime>(variables),
        VariabeleValueKind.TimeSpan => VariabeleBinding.GetNames<TimeSpan>(variables),
        VariabeleValueKind.Color => VariabeleBinding.GetNames<System.Drawing.Color>(variables),
        VariabeleValueKind.ColorOrBrush => VariabeleBinding.GetNames<System.Drawing.Color>(variables).Concat(VariabeleBinding.GetNames<System.Windows.Media.Brush>(variables)),
        _ => throw new InvalidOperationException("Unsupported property kind.")
    };

    private void Refresh()
    {
        if (SourceSelector is null) return;
        var names = Variables is null ? [] : GetNames(Variables).Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        var selectedName = PropertyName ?? string.Empty;
        var options = new List<SourceOption> { new("Direct value", string.Empty) };
        options.AddRange(names.Select(name => new SourceOption("Variabele: " + name, name)));
        if (selectedName.Length > 0 && !names.Contains(selectedName, StringComparer.Ordinal))
            options.Add(new SourceOption("Unavailable property: " + selectedName, selectedName));
        _refreshing = true;
        try
        {
            VariableGrouping.SetSource(SourceSelector, options);
            SourceSelector.SelectedItem = options.First(option => option.Name == selectedName);
            var direct = selectedName.Length == 0 && !HideDirectEditor;
            DirectColumn.Width = direct ? new GridLength(2, GridUnitType.Star) : new GridLength(0);
            LiteralEditor.Visibility = direct && Kind is not (VariabeleValueKind.Boolean or VariabeleValueKind.Color or VariabeleValueKind.ColorOrBrush) ? Visibility.Visible : Visibility.Collapsed;
            BooleanEditor.Visibility = direct && Kind == VariabeleValueKind.Boolean ? Visibility.Visible : Visibility.Collapsed;
            ColorEditor.Visibility = direct && Kind is VariabeleValueKind.Color or VariabeleValueKind.ColorOrBrush ? Visibility.Visible : Visibility.Collapsed;
        }
        finally { _refreshing = false; }
        UpdateStatus(names);
    }

    private void SourceSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_refreshing && SourceSelector.SelectedItem is SourceOption option)
        {
            if (CommitTextOnLostFocus && string.IsNullOrEmpty(PropertyName)) CommitLiteralText();
            SetCurrentValue(PropertyNameProperty, option.Name);
        }
    }

    private void LiteralEditor_TextChanged(object sender, TextChangedEventArgs e)
    {
        var binding = LiteralEditor.GetBindingExpression(TextBox.TextProperty);
        _textPending = binding?.IsDirty == true;
        if (!CommitTextOnLostFocus && _textPending) CommitLiteralText();
    }

    private void LiteralEditor_LostKeyboardFocus(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
    {
        if (CommitTextOnLostFocus) CommitLiteralText();
    }

    private void CommitLiteralText()
    {
        var binding = LiteralEditor.GetBindingExpression(TextBox.TextProperty);
        if (_textPending && binding?.IsDirty == true) binding.UpdateSource();
        _textPending = false;
    }

    private void UpdateStatus(string[]? names = null)
    {
        var name = PropertyName ?? string.Empty;
        string status;
        if (name.Length != 0)
        {
            names ??= Variables is null ? [] : GetNames(Variables).ToArray();
            status = names.Contains(name, StringComparer.Ordinal) ? string.Empty : "The selected property is unavailable or has the wrong type.";
        }
        else
        {
            var text = LiteralValue ?? string.Empty;
            var culture = CultureInfo.CurrentCulture;
            var valid = Kind switch
            {
                VariabeleValueKind.Number or VariabeleValueKind.NumberOrBoolean or VariabeleValueKind.Double => double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, culture, out var number) && double.IsFinite(number),
                VariabeleValueKind.Integer => int.TryParse(text, NumberStyles.Integer, culture, out _),
                VariabeleValueKind.Boolean => BooleanValueParser.TryParse(text, out _),
                VariabeleValueKind.String => true,
                VariabeleValueKind.DateTime => DateTime.TryParse(text, culture, DateTimeStyles.RoundtripKind, out _),
                VariabeleValueKind.TimeSpan => TimeSpan.TryParse(text, culture, out _),
                VariabeleValueKind.Color or VariabeleValueKind.ColorOrBrush => ColorValue.TryParse(text, out _),
                _ => false
            };
            status = valid ? string.Empty : $"Enter a valid {Kind} value.";
        }
        SetValue(StatusPropertyKey, status);
        SetValue(IsValidPropertyKey, status.Length == 0);
    }

    private sealed record SourceOption(string DisplayName, string Name) : VariableGrouping.IVariableNameOption
    {
        public string GroupedDisplayName => Name.Length == 0 ? DisplayName :
            DisplayName[..^Name.Length] + VariableNameGrouping.GetDisplayName(Name);
    }
}
