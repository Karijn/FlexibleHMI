using System.Globalization;
using System.Windows;
using Controls.UI;
using CommunityToolkit.Mvvm.ComponentModel;

namespace GridControl;

/// <summary>The size of one grid row or column.</summary>
public sealed class GridTrackDefinition : ObservableObject
{
    private readonly Action _changed;
    private string _size = "";

    internal GridTrackDefinition(GridControlViewModel owner, string label, Action resolved, Action changed)
    {
        Label = label;
        _changed = changed;
        Binding = owner.NewBinding("Track.Size", BaseControlVariabeleKind.Size, () => _size);
        Binding.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(BaseControlVariabeleBinding.Effective)) resolved(); };
        Field = new GridTextField(label, Binding, () => Size, text => Size = text);
    }

    public string Label { get; }
    public BaseControlVariabeleBinding Binding { get; }
    public GridTextField Field { get; }

    /// <summary>Blank uses the default sizing; otherwise a pixel size, Auto, or a star size such as 2*.</summary>
    public string Size
    {
        get => _size;
        set
        {
            var text = value?.Trim() ?? "";
            ParseSize(text);
            if (SetProperty(ref _size, text))
            {
                Field.Refresh();
                _changed();
            }
        }
    }

    /// <summary>The size from the selected property when it resolves, otherwise from the direct value.</summary>
    public GridLength? EffectiveLength => Binding.PropertyName.Length > 0 && Binding.Effective is double pixels ? new GridLength(pixels) : ParseSize(_size);

    internal static GridLength? ParseSize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            var length = (GridLength)new GridLengthConverter().ConvertFrom(null, CultureInfo.InvariantCulture, text.Trim())!;
            if (!double.IsFinite(length.Value) || length.Value < 0) throw new InvalidOperationException("Size must be a non-negative finite value.");
            return length;
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException or NotSupportedException or OverflowException)
        {
            throw new InvalidOperationException("Enter a non-negative pixel size, Auto, or a star size such as 2*.", exception);
        }
    }

    internal void Load(string size, string? source)
    {
        ParseSize(size);
        _size = size.Trim();
        Binding.PropertyName = source ?? "";
        OnPropertyChanged(nameof(Size));
        OnPropertyChanged(nameof(EffectiveLength));
        Field.Refresh();
    }
}
