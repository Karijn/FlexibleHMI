using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Media;
using Controls.UI;

namespace GridControl;

/// <summary>One editable setting of a cell or track, with its optional Variabele Manager property.</summary>
public abstract class GridField(string label, BaseControlVariabeleBinding binding) : ObservableObject
{
    public string Label { get; } = label;
    public BaseControlVariabeleBinding Binding { get; } = binding;
    public void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>A text or number setting. The setter throws for invalid input so the editor can report it.</summary>
public sealed class GridTextField(string label, BaseControlVariabeleBinding binding, Func<string> get, Action<string> set) : GridField(label, binding)
{
    public string Text
    {
        get => get();
        set { set(value); OnPropertyChanged(); }
    }
}

public sealed class GridChoiceField(string label, BaseControlVariabeleBinding binding, IReadOnlyList<string> choices, Func<string> get, Action<string> set) : GridField(label, binding)
{
    public IReadOnlyList<string> Choices { get; } = choices;

    public string Value
    {
        get => get();
        set { set(value); OnPropertyChanged(); }
    }
}

public sealed class GridColorField(string label, BaseControlVariabeleBinding binding, Func<Color> get, Action<Color> set) : GridField(label, binding)
{
    public Color Value
    {
        get => get();
        set { set(value); OnPropertyChanged(); }
    }
}

public sealed class GridBoolField(string label, BaseControlVariabeleBinding binding, Func<bool> get, Action<bool> set) : GridField(label, binding)
{
    public bool Value
    {
        get => get();
        set { set(value); OnPropertyChanged(); }
    }
}
