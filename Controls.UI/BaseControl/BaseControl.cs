using Controls.Interfaces;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace Controls.UI;

public class BaseControl : UserControl, IBaseControl
{
    static BaseControl()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(BaseControl), new FrameworkPropertyMetadata(typeof(BaseControl)));
        WidthProperty.OverrideMetadata(typeof(BaseControl), new FrameworkPropertyMetadata(double.NaN, null, CoerceWidth));
        HeightProperty.OverrideMetadata(typeof(BaseControl), new FrameworkPropertyMetadata(double.NaN, null, CoerceHeight));
    }

    public static readonly DependencyProperty KeepAspectRatioProperty = DependencyProperty.Register(nameof(KeepAspectRatio), typeof(bool), typeof(BaseControl), new PropertyMetadata(false, OnFitPropertyChanged));

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(BaseControl), new PropertyMetadata(string.Empty), IsNotNull);
    public static readonly DependencyProperty TitleFontProperty = DependencyProperty.Register(nameof(TitleFont), typeof(FontFamily), typeof(BaseControl), new PropertyMetadata(SystemFonts.MessageFontFamily), IsNotNull);
    public static readonly DependencyProperty TitleFontSizeProperty = DependencyProperty.Register(nameof(TitleFontSize), typeof(double), typeof(BaseControl), new PropertyMetadata(16d), IsValidFontSize);
    public static readonly DependencyProperty TitlePlacementProperty = DependencyProperty.Register(nameof(TitlePlacement), typeof(CaptionPlacement), typeof(BaseControl), new PropertyMetadata(CaptionPlacement.AboveLeft), IsValidPlacement);
    public static readonly DependencyProperty TitleColorProperty = DependencyProperty.Register(nameof(TitleColor), typeof(Color), typeof(BaseControl), new PropertyMetadata(Colors.Black));
    public static readonly DependencyProperty SubTitleProperty = DependencyProperty.Register(nameof(SubTitle), typeof(string), typeof(BaseControl), new PropertyMetadata(string.Empty), IsNotNull);
    public static readonly DependencyProperty SubTitleFontProperty = DependencyProperty.Register(nameof(SubTitleFont), typeof(FontFamily), typeof(BaseControl), new PropertyMetadata(SystemFonts.MessageFontFamily), IsNotNull);
    public static readonly DependencyProperty SubTitleFontSizeProperty = DependencyProperty.Register(nameof(SubTitleFontSize), typeof(double), typeof(BaseControl), new PropertyMetadata(12d), IsValidFontSize);
    public static readonly DependencyProperty SubTitlePlacementProperty = DependencyProperty.Register(nameof(SubTitlePlacement), typeof(CaptionPlacement), typeof(BaseControl), new PropertyMetadata(CaptionPlacement.AboveLeft), IsValidPlacement);
    public static readonly DependencyProperty SubTitleColorProperty = DependencyProperty.Register(nameof(SubTitleColor), typeof(Color), typeof(BaseControl), new PropertyMetadata(Colors.Black));
    public static readonly DependencyProperty BackgroundColorProperty = DependencyProperty.Register(nameof(BackgroundColor), typeof(Color), typeof(BaseControl), new PropertyMetadata(Colors.Transparent));
    public static readonly DependencyProperty DisabledBackgroundColorProperty = DependencyProperty.Register(nameof(DisabledBackgroundColor), typeof(Color), typeof(BaseControl), new PropertyMetadata(Colors.LightGray));
    public static readonly DependencyProperty BorderColorProperty = DependencyProperty.Register(nameof(BorderColor), typeof(Color), typeof(BaseControl), new PropertyMetadata(Colors.Black));
    public static readonly DependencyProperty BorderWidthProperty = DependencyProperty.Register(nameof(BorderWidth), typeof(double), typeof(BaseControl), new PropertyMetadata(1d), IsValidWidth);
    public static readonly DependencyProperty BorderCornerRadiusProperty = DependencyProperty.Register(nameof(BorderCornerRadius), typeof(double), typeof(BaseControl), new PropertyMetadata(0d), IsValidWidth);
    public static readonly DependencyProperty SelectedBorderColorProperty = DependencyProperty.Register(nameof(SelectedBorderColor), typeof(Color), typeof(BaseControl), new PropertyMetadata(Colors.DodgerBlue));
    public static readonly DependencyProperty ErrorBorderColorProperty = DependencyProperty.Register(nameof(ErrorBorderColor), typeof(Color), typeof(BaseControl), new PropertyMetadata(Colors.Red));
    public static readonly DependencyProperty IsSelectedProperty = DependencyProperty.Register(nameof(IsSelected), typeof(bool), typeof(BaseControl), new PropertyMetadata(false));
    public static readonly DependencyProperty HasErrorProperty = DependencyProperty.Register(nameof(HasError), typeof(bool), typeof(BaseControl), new PropertyMetadata(false));
    public static readonly DependencyProperty SelectedBorderWidthProperty = DependencyProperty.Register(nameof(SelectedBorderWidth), typeof(double), typeof(BaseControl), new PropertyMetadata(2d), IsValidWidth);
    public static readonly DependencyProperty ErrorBorderWidthProperty = DependencyProperty.Register(nameof(ErrorBorderWidth), typeof(double), typeof(BaseControl), new PropertyMetadata(2d), IsValidWidth);

    public static readonly DependencyProperty AppearanceBindingsProperty = DependencyProperty.Register(nameof(AppearanceBindings), typeof(IReadOnlyDictionary<string, BaseControlVariabeleBinding>), typeof(BaseControl), new PropertyMetadata(null, OnAppearanceBindingsChanged));
    public static readonly DependencyProperty TitleBrushProperty = RegisterBrush(nameof(TitleBrush));
    public static readonly DependencyProperty SubTitleBrushProperty = RegisterBrush(nameof(SubTitleBrush));
    public static readonly DependencyProperty BackgroundBrushProperty = RegisterBrush(nameof(BackgroundBrush));
    public static readonly DependencyProperty DisabledBackgroundBrushProperty = RegisterBrush(nameof(DisabledBackgroundBrush));
    public static readonly DependencyProperty BorderBrushOverrideProperty = RegisterBrush(nameof(BorderBrushOverride));
    public static readonly DependencyProperty SelectedBorderBrushProperty = RegisterBrush(nameof(SelectedBorderBrush));
    public static readonly DependencyProperty ErrorBorderBrushProperty = RegisterBrush(nameof(ErrorBorderBrush));

    public bool KeepAspectRatio { get => (bool)GetValue(KeepAspectRatioProperty); set => SetValue(KeepAspectRatioProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public FontFamily TitleFont { get => (FontFamily)GetValue(TitleFontProperty); set => SetValue(TitleFontProperty, value); }
    public double TitleFontSize { get => (double)GetValue(TitleFontSizeProperty); set => SetValue(TitleFontSizeProperty, value); }
    public CaptionPlacement TitlePlacement { get => (CaptionPlacement)GetValue(TitlePlacementProperty); set => SetValue(TitlePlacementProperty, value); }
    public Color TitleColor { get => (Color)GetValue(TitleColorProperty); set => SetValue(TitleColorProperty, value); }
    public string SubTitle { get => (string)GetValue(SubTitleProperty); set => SetValue(SubTitleProperty, value); }
    public FontFamily SubTitleFont { get => (FontFamily)GetValue(SubTitleFontProperty); set => SetValue(SubTitleFontProperty, value); }
    public double SubTitleFontSize { get => (double)GetValue(SubTitleFontSizeProperty); set => SetValue(SubTitleFontSizeProperty, value); }
    public CaptionPlacement SubTitlePlacement { get => (CaptionPlacement)GetValue(SubTitlePlacementProperty); set => SetValue(SubTitlePlacementProperty, value); }
    public Color SubTitleColor { get => (Color)GetValue(SubTitleColorProperty); set => SetValue(SubTitleColorProperty, value); }
    public Color BackgroundColor { get => (Color)GetValue(BackgroundColorProperty); set => SetValue(BackgroundColorProperty, value); }
    public Color DisabledBackgroundColor { get => (Color)GetValue(DisabledBackgroundColorProperty); set => SetValue(DisabledBackgroundColorProperty, value); }
    public Color BorderColor { get => (Color)GetValue(BorderColorProperty); set => SetValue(BorderColorProperty, value); }
    public double BorderWidth { get => (double)GetValue(BorderWidthProperty); set => SetValue(BorderWidthProperty, value); }
    public double BorderCornerRadius { get => (double)GetValue(BorderCornerRadiusProperty); set => SetValue(BorderCornerRadiusProperty, value); }
    public Color SelectedBorderColor { get => (Color)GetValue(SelectedBorderColorProperty); set => SetValue(SelectedBorderColorProperty, value); }
    public Color ErrorBorderColor { get => (Color)GetValue(ErrorBorderColorProperty); set => SetValue(ErrorBorderColorProperty, value); }
    public bool IsSelected { get => (bool)GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }
    public bool HasError { get => (bool)GetValue(HasErrorProperty); set => SetValue(HasErrorProperty, value); }
    public double SelectedBorderWidth { get => (double)GetValue(SelectedBorderWidthProperty); set => SetValue(SelectedBorderWidthProperty, value); }
    public double ErrorBorderWidth { get => (double)GetValue(ErrorBorderWidthProperty); set => SetValue(ErrorBorderWidthProperty, value); }

    public IReadOnlyDictionary<string, BaseControlVariabeleBinding>? AppearanceBindings { get => (IReadOnlyDictionary<string, BaseControlVariabeleBinding>?)GetValue(AppearanceBindingsProperty); set => SetValue(AppearanceBindingsProperty, value); }
    public Brush? TitleBrush { get => (Brush?)GetValue(TitleBrushProperty); set => SetValue(TitleBrushProperty, value); }
    public Brush? SubTitleBrush { get => (Brush?)GetValue(SubTitleBrushProperty); set => SetValue(SubTitleBrushProperty, value); }
    public Brush? BackgroundBrush { get => (Brush?)GetValue(BackgroundBrushProperty); set => SetValue(BackgroundBrushProperty, value); }
    public Brush? DisabledBackgroundBrush { get => (Brush?)GetValue(DisabledBackgroundBrushProperty); set => SetValue(DisabledBackgroundBrushProperty, value); }
    public Brush? BorderBrushOverride { get => (Brush?)GetValue(BorderBrushOverrideProperty); set => SetValue(BorderBrushOverrideProperty, value); }
    public Brush? SelectedBorderBrush { get => (Brush?)GetValue(SelectedBorderBrushProperty); set => SetValue(SelectedBorderBrushProperty, value); }
    public Brush? ErrorBorderBrush { get => (Brush?)GetValue(ErrorBorderBrushProperty); set => SetValue(ErrorBorderBrushProperty, value); }

    private static DependencyProperty RegisterBrush(string name) => DependencyProperty.Register(name, typeof(Brush), typeof(BaseControl), new PropertyMetadata(null));

    internal void RefreshFit()
    {
        CoerceValue(WidthProperty);
        CoerceValue(HeightProperty);
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == DataContextProperty || e.Property == MarginProperty) RefreshFit();
    }

    private static void OnFitPropertyChanged(DependencyObject target, DependencyPropertyChangedEventArgs args) => ((BaseControl)target).RefreshFit();
    private static object CoerceWidth(DependencyObject target, object value) => ((BaseControl)target).FitDimension((double)value, true);
    private static object CoerceHeight(DependencyObject target, object value) => ((BaseControl)target).FitDimension((double)value, false);

    private double FitDimension(double original, bool width)
    {
        var slot = ResponsiveGridFit.GetSlot(this);
        if (slot is null || !ReferenceEquals(DataContext, slot.Model)) return original;
        var margin = Margin;
        double availableWidth = Math.Max(0, slot.Size.Width - margin.Left - margin.Right);
        double availableHeight = Math.Max(0, slot.Size.Height - margin.Top - margin.Bottom);
        if (KeepAspectRatio && AppearanceBindings is { } bindings &&
            bindings.TryGetValue(nameof(BaseControlViewModel.Width), out var widthBinding) &&
            bindings.TryGetValue(nameof(BaseControlViewModel.Height), out var heightBinding) &&
            widthBinding.Effective is double naturalWidth && heightBinding.Effective is double naturalHeight &&
            double.IsFinite(naturalWidth) && double.IsFinite(naturalHeight) && naturalWidth > 0 && naturalHeight > 0)
        {
            if (naturalWidth >= naturalHeight)
            {
                double ratio = naturalHeight / naturalWidth;
                if (availableWidth * ratio <= availableHeight) availableHeight = availableWidth * ratio;
                else availableWidth = availableHeight / ratio;
            }
            else
            {
                double ratio = naturalWidth / naturalHeight;
                if (availableHeight * ratio <= availableWidth) availableWidth = availableHeight * ratio;
                else availableHeight = availableWidth / ratio;
            }
        }
        return width ? availableWidth : availableHeight;
    }

    private void FitBindingChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(BaseControlVariabeleBinding.Effective)) RefreshFit();
    }

    private static void OnAppearanceBindingsChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        var control = (BaseControl)target;
        if (args.OldValue is IReadOnlyDictionary<string, BaseControlVariabeleBinding> previous)
            foreach (var name in new[] { nameof(BaseControlViewModel.Width), nameof(BaseControlViewModel.Height), nameof(BaseControlViewModel.KeepAspectRatio) })
                if (previous.TryGetValue(name, out var binding)) PropertyChangedEventManager.RemoveHandler(binding, control.FitBindingChanged, nameof(BaseControlVariabeleBinding.Effective));
        var bindings = (IReadOnlyDictionary<string, BaseControlVariabeleBinding>?)args.NewValue;
        if (bindings is not null)
            foreach (var name in new[] { nameof(BaseControlViewModel.Width), nameof(BaseControlViewModel.Height), nameof(BaseControlViewModel.KeepAspectRatio) })
                if (bindings.TryGetValue(name, out var binding)) PropertyChangedEventManager.AddHandler(binding, control.FitBindingChanged, nameof(BaseControlVariabeleBinding.Effective));
        control.RefreshFit();
        foreach (var (name, property) in new[]
        {
            (nameof(TitleColor), TitleBrushProperty), (nameof(SubTitleColor), SubTitleBrushProperty),
            (nameof(BackgroundColor), BackgroundBrushProperty), (nameof(DisabledBackgroundColor), DisabledBackgroundBrushProperty),
            (nameof(BorderColor), BorderBrushOverrideProperty), (nameof(SelectedBorderColor), SelectedBorderBrushProperty),
            (nameof(ErrorBorderColor), ErrorBorderBrushProperty)
        })
        {
            BindingOperations.ClearBinding(control, property);
            if (bindings is not null && bindings.TryGetValue(name, out var source))
                BindingOperations.SetBinding(control, property, new Binding(nameof(BaseControlVariabeleBinding.EffectiveBrush)) { Source = source });
        }
    }

    private static bool IsNotNull(object value) => value is not null;
    private static bool IsValidFontSize(object value) => double.IsFinite((double)value) && (double)value > 0;
    private static bool IsValidWidth(object value) => double.IsFinite((double)value) && (double)value >= 0;
    private static bool IsValidPlacement(object value) => Enum.IsDefined((CaptionPlacement)value);
}
