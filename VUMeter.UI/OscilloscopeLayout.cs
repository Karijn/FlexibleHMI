using System.Windows;
using System.Windows.Controls;

namespace VUMeter.UI;

/// <summary>Sizes the plot to its preferred dimensions or the available grid cell.</summary>
public sealed class OscilloscopeLayout : Decorator
{
    public static readonly DependencyProperty PreferredWidthProperty = DependencyProperty.Register(nameof(PreferredWidth), typeof(double), typeof(OscilloscopeLayout), new FrameworkPropertyMetadata(500d, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty PreferredHeightProperty = DependencyProperty.Register(nameof(PreferredHeight), typeof(double), typeof(OscilloscopeLayout), new FrameworkPropertyMetadata(320d, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty FitCellProperty = DependencyProperty.Register(nameof(FitCell), typeof(bool), typeof(OscilloscopeLayout), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty KeepAspectRatioProperty = DependencyProperty.Register(nameof(KeepAspectRatio), typeof(bool), typeof(OscilloscopeLayout), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double PreferredWidth { get => (double)GetValue(PreferredWidthProperty); set => SetValue(PreferredWidthProperty, value); }
    public double PreferredHeight { get => (double)GetValue(PreferredHeightProperty); set => SetValue(PreferredHeightProperty, value); }
    public bool FitCell { get => (bool)GetValue(FitCellProperty); set => SetValue(FitCellProperty, value); }
    public bool KeepAspectRatio { get => (bool)GetValue(KeepAspectRatioProperty); set => SetValue(KeepAspectRatioProperty, value); }

    private Size Fit(Size available)
    {
        var width = FitCell && double.IsFinite(available.Width) ? available.Width : Math.Min(PreferredWidth, available.Width);
        var height = FitCell && double.IsFinite(available.Height) ? available.Height : Math.Min(PreferredHeight, available.Height);
        if (KeepAspectRatio)
        {
            var scale = Math.Min(width / PreferredWidth, height / PreferredHeight);
            width = PreferredWidth * scale;
            height = PreferredHeight * scale;
        }
        return new Size(Math.Max(0, width), Math.Max(0, height));
    }

    protected override Size MeasureOverride(Size constraint)
    {
        var size = Fit(constraint);
        Child?.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var size = Fit(arrangeSize);
        Child?.Arrange(new Rect((arrangeSize.Width - size.Width) / 2, (arrangeSize.Height - size.Height) / 2, size.Width, size.Height));
        return arrangeSize;
    }
}

/// <summary>Sizes the plot to its preferred dimensions or the available grid cell.</summary>
public sealed class LedBarLayout : Decorator
{
    public static readonly DependencyProperty PreferredWidthProperty = DependencyProperty.Register(nameof(PreferredWidth), typeof(double), typeof(LedBarLayout), new FrameworkPropertyMetadata(500d, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty PreferredHeightProperty = DependencyProperty.Register(nameof(PreferredHeight), typeof(double), typeof(LedBarLayout), new FrameworkPropertyMetadata(320d, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty FitCellProperty = DependencyProperty.Register(nameof(FitCell), typeof(bool), typeof(LedBarLayout), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty KeepAspectRatioProperty = DependencyProperty.Register(nameof(KeepAspectRatio), typeof(bool), typeof(LedBarLayout), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double PreferredWidth { get => (double)GetValue(PreferredWidthProperty); set => SetValue(PreferredWidthProperty, value); }
    public double PreferredHeight { get => (double)GetValue(PreferredHeightProperty); set => SetValue(PreferredHeightProperty, value); }
    public bool FitCell { get => (bool)GetValue(FitCellProperty); set => SetValue(FitCellProperty, value); }
    public bool KeepAspectRatio { get => (bool)GetValue(KeepAspectRatioProperty); set => SetValue(KeepAspectRatioProperty, value); }

    private Size Fit(Size available)
    {
        var width = FitCell && double.IsFinite(available.Width) ? available.Width : Math.Min(PreferredWidth, available.Width);
        var height = FitCell && double.IsFinite(available.Height) ? available.Height : Math.Min(PreferredHeight, available.Height);
        if (KeepAspectRatio)
        {
            var scale = Math.Min(width / PreferredWidth, height / PreferredHeight);
            width = PreferredWidth * scale;
            height = PreferredHeight * scale;
        }
        return new Size(Math.Max(0, width), Math.Max(0, height));
    }

    protected override Size MeasureOverride(Size constraint)
    {
        var size = Fit(constraint);
        Child?.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var size = Fit(arrangeSize);
        Child?.Arrange(new Rect((arrangeSize.Width - size.Width) / 2, (arrangeSize.Height - size.Height) / 2, size.Width, size.Height));
        return arrangeSize;
    }
}
