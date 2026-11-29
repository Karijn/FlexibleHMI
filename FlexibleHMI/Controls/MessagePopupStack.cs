using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FlexibleHMI.Controls;

/// <summary>Displays independently timed, vertically stacked messages.</summary>
public class MessagePopupStack : StackPanel
{
    private static readonly TimeSpan FadeDuration = TimeSpan.FromMilliseconds(250);

    /// <summary>Shows a message with the specified border color and fully visible duration.</summary>
    /// <remarks>Call on the control's UI thread. The fade-in and fade-out are additional to the display duration.</remarks>
    public void ShowMessage(string message, Color borderColor, TimeSpan displayDuration)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(message);
        if (displayDuration < TimeSpan.Zero || displayDuration > TimeSpan.MaxValue - FadeDuration - FadeDuration)
        {
            throw new ArgumentOutOfRangeException(nameof(displayDuration));
        }

        var text = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap };
        text.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundBrush");
        var popup = new Border
        {
            BorderBrush = new SolidColorBrush(borderColor),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 8),
            Opacity = 0,
            Child = text
        };
        popup.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");

        var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(FadeDuration)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(FadeDuration + displayDuration)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(FadeDuration + displayDuration + FadeDuration)));
        fade.Completed += (_, _) => Children.Remove(popup);
        Children.Add(popup);
        popup.BeginAnimation(OpacityProperty, fade);
    }
}
