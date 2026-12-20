using System.Text.Json;
using VariabeleManager.Interfaces;

namespace VariabeleManager.Maui;

/// <summary>Edits variables in the host's shared, in-memory store.</summary>
public sealed class VariableManagerPage : ContentPage
{
    private readonly IStructTypeRegistry _registry;
    private readonly SearchBar _filter = new() { Placeholder = "Filter variables" };
    private readonly CollectionView _list = new() { SelectionMode = SelectionMode.Single, HeightRequest = 180 };
    private readonly Entry _name = new() { Placeholder = "Variable name" };
    private readonly Entry _type = new() { Placeholder = "Type, e.g. Double or Struct:Vector3" };
    private readonly Editor _value = new() { Placeholder = "Value", AutoSize = EditorAutoSizeOption.TextChanges, MinimumHeightRequest = 80 };
    private readonly Label _status = new();
    private string? _selectedName;
    private object? _selectedValue;
    private bool _refreshPending;

    public VariableManagerPage(IVariableHandler variables, IStructTypeRegistry registry)
    {
        Variables = variables ?? throw new ArgumentNullException(nameof(variables));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        Title = "Variables";
        _list.ItemTemplate = new DataTemplate(() =>
        {
            var label = new Label { Padding = new Thickness(4), LineBreakMode = LineBreakMode.TailTruncation };
            label.SetBinding(Label.TextProperty, ".");
            return label;
        });
        _filter.TextChanged += (_, _) => Refresh();
        _list.SelectionChanged += SelectVariable;
        var newButton = new Button { Text = "New" };
        var saveButton = new Button { Text = "Apply" };
        var deleteButton = new Button { Text = "Delete" };
        newButton.Clicked += (_, _) => ClearEditor();
        saveButton.Clicked += SaveClicked;
        deleteButton.Clicked += DeleteClicked;
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16, Spacing = 8,
                Children =
                {
                    new Label { Text = "Variable Manager", FontSize = 24 },
                    new Label { Text = "Changes affect the running application only; they are not saved to the HMI file." },
                    _filter, _list,
                    new HorizontalStackLayout { Spacing = 8, Children = { newButton, saveButton, deleteButton } },
                    _name, _type,
                    new Label { Text = "Types: Integer, Double, Boolean, String, DateTime, TimeSpan, Color, Matrix, Struct:name, Array:element type. Structs, arrays and matrices use JSON." },
                    _value, _status
                }
            }
        };
    }

    public IVariableHandler Variables { get; }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Variables.VariableChanged += OnVariableChanged;
        Refresh();
    }

    protected override void OnDisappearing()
    {
        Variables.VariableChanged -= OnVariableChanged;
        base.OnDisappearing();
    }

    private void OnVariableChanged(object? sender, VariableChanged e)
    {
        lock (_list)
        {
            if (_refreshPending) return;
            _refreshPending = true;
        }
        MainThread.BeginInvokeOnMainThread(() =>
        {
            lock (_list) _refreshPending = false;
            Refresh();
        });
    }

    private void Refresh()
    {
        var filter = _filter.Text ?? string.Empty;
        _list.ItemsSource = Variables.GetVariableNames().Where(name => name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ThenBy(name => name, StringComparer.Ordinal).ToArray();
    }

    private void SelectVariable(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not string name) return;
        if (!Variables.TryGet<object>(name, out var value) || value is null)
        {
            _status.Text = $"Variable '{name}' no longer exists or has a null value.";
            return;
        }
        try
        {
            var formatted = DocumentVariables.FormatValue(value, _registry);
            _selectedName = name;
            _selectedValue = value;
            _name.Text = name;
            _name.IsReadOnly = true;
            _type.Text = formatted.Type;
            _type.IsReadOnly = true;
            _value.Text = formatted.Text;
            _status.Text = "Edit the value and select Apply. Select New to add a variable.";
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException or JsonException)
        {
            ClearEditor();
            _status.Text = $"Cannot edit '{name}': {exception.Message}";
        }
    }

    private void ClearEditor()
    {
        _selectedName = null;
        _selectedValue = null;
        _list.SelectedItem = null;
        _name.IsReadOnly = false;
        _type.IsReadOnly = false;
        _name.Text = string.Empty;
        _type.Text = "Double";
        _value.Text = string.Empty;
        _status.Text = "Enter a name, type and value to add a variable.";
    }

    private void SaveClicked(object? sender, EventArgs e)
    {
        try
        {
            var name = _name.Text?.Trim();
            var type = _type.Text?.Trim();
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(type)) throw new InvalidDataException("A name and type are required.");
            var value = DocumentVariables.ParseValue(type, _value.Text ?? string.Empty, _registry);
            if (_selectedName is null)
            {
                if (!Variables.TryAdd(name, value)) throw new InvalidDataException($"Variable '{name}' already exists.");
            }
            else
            {
                if (!Variables.TryGet<object>(_selectedName, out var current) || !Equals(current, _selectedValue))
                    throw new InvalidDataException("The variable changed since it was selected. Select it again before applying your edit.");
                Variables.Set(_selectedName, value);
            }
            _selectedName = name;
            _selectedValue = value;
            _name.IsReadOnly = true;
            _type.IsReadOnly = true;
            _status.Text = $"Applied '{name}' in memory.";
        }
        catch (Exception exception) when (exception is InvalidDataException or FormatException or ArgumentException or JsonException)
        {
            _status.Text = $"Could not apply variable: {exception.Message}";
        }
    }

    private async void DeleteClicked(object? sender, EventArgs e)
    {
        var name = _selectedName;
        if (name is null) { _status.Text = "Select a variable to delete."; return; }
        if (!await DisplayAlertAsync("Delete variable?", $"Delete '{name}' from the running application?", "Delete", "Cancel")) return;
        if (!Variables.TryGet<object>(name, out var current) || !Equals(current, _selectedValue))
        {
            _status.Text = "The variable changed since it was selected. Select it again before deleting.";
            return;
        }
        if (!Variables.Remove(name)) { _status.Text = $"Variable '{name}' no longer exists."; return; }
        ClearEditor();
        _status.Text = $"Deleted '{name}' in memory.";
    }
}
