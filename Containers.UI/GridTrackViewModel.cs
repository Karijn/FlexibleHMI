using CommunityToolkit.Mvvm.ComponentModel;
using System.Globalization;
using System.Windows;

namespace Containers.UI;

internal sealed class GridTrackViewModel(int index, Action changed) : ObservableObject
{
    private string _size = "";

    public int Index { get; } = index;

    public string Size
    {
        get => _size;
        set
        {
            var text = value?.Trim() ?? "";
            ParseSize(text);
            if (SetProperty(ref _size, text)) changed();
        }
    }

    internal static GridLength? ParseSize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            var length = (GridLength)new GridLengthConverter().ConvertFrom(null, CultureInfo.InvariantCulture, text.Trim())!;
            if (!double.IsFinite(length.Value) || length.Value < 0)
                throw new InvalidOperationException("Track size must be a non-negative finite value.");
            return length;
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException or NotSupportedException or OverflowException)
        {
            throw new InvalidOperationException("Enter a non-negative pixel size, Auto, or a star size such as 2*.", exception);
        }
    }
}
