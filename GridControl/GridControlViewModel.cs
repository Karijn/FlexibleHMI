using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;

namespace GridControl;

/// <summary>Document settings, cells and Variabele Manager bindings of the cell grid.</summary>
public sealed class GridControlViewModel : BaseControlViewModel, ICellPositionDropTarget
{
    public const string KindName = "grid-control";
    public const int MaxTracks = 100;
    private const double DefaultSize = 240;

    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly Queue<GridCellDefinition?> _pendingCells = new();
    private bool _attached;
    private int _version;
    private int _rowCount = 2, _columnCount = 2;
    private bool _equalRowHeights = true, _equalColumnWidths = true, _showGrid, _showCellBorders = true;

    public GridControlViewModel(IVariableHandler variables) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        Name = "Cell grid";
        Description = "Square grid of stack or wrap cells that hold controls";
        Image = TreeItemOption.CreateDiamondImage(Colors.SeaGreen);
        // Square by default; the global width/height defaults are not square. Both stay editable.
        Bindings[nameof(Width)].PropertyName = "";
        Bindings[nameof(Height)].PropertyName = "";
        SetSizeDirect(DefaultSize, DefaultSize);
        AddBinding(nameof(RowCount), BaseControlVariabeleKind.Number, () => RowCount);
        AddBinding(nameof(ColumnCount), BaseControlVariabeleKind.Number, () => ColumnCount);
        AddBinding(nameof(EqualRowHeights), BaseControlVariabeleKind.Boolean, () => EqualRowHeights);
        AddBinding(nameof(EqualColumnWidths), BaseControlVariabeleKind.Boolean, () => EqualColumnWidths);
        AddBinding(nameof(ShowGrid), BaseControlVariabeleKind.Boolean, () => ShowGrid);
        AddBinding(nameof(ShowCellBorders), BaseControlVariabeleKind.Boolean, () => ShowCellBorders);
        GridFields =
        [
            new GridTextField("Rows (1-100)", Bindings[nameof(RowCount)], () => RowCount.ToString(CultureInfo.InvariantCulture), text => RowCount = ParseCount(text)),
            new GridTextField("Columns (1-100)", Bindings[nameof(ColumnCount)], () => ColumnCount.ToString(CultureInfo.InvariantCulture), text => ColumnCount = ParseCount(text)),
            new GridBoolField("Equal row heights", Bindings[nameof(EqualRowHeights)], () => EqualRowHeights, value => EqualRowHeights = value),
            new GridBoolField("Equal column widths", Bindings[nameof(EqualColumnWidths)], () => EqualColumnWidths, value => EqualColumnWidths = value),
            new GridBoolField("Show grid", Bindings[nameof(ShowGrid)], () => ShowGrid, value => ShowGrid = value),
            new GridBoolField("Show cell borders", Bindings[nameof(ShowCellBorders)], () => ShowCellBorders, value => ShowCellBorders = value),
        ];
        AddCellCommand = new RelayCommand(() => { var (row, column) = FindFreeSlot(); AddCell(row, column); });
        RemoveCellCommand = new RelayCommand<GridCellDefinition>(cell => { if (cell is not null) RemoveCell(cell); });
        ResizeTracks(RowTracks, _rowCount, true);
        ResizeTracks(ColumnTracks, _columnCount, false);
        for (var column = 0; column < _columnCount; column++)
            for (var row = 0; row < _rowCount; row++)
                AddCell(row, column);
        Children.CollectionChanged += OnChildrenChanged;
    }

    public override string Kind => KindName;
    public override int MaxChildren => -1;
    public override string ChildRule => "Any number of controls";
    public override bool CanAcceptChildren => true;

    public IReadOnlyList<GridField> GridFields { get; }
    public ObservableCollection<GridTrackDefinition> RowTracks { get; } = [];
    public ObservableCollection<GridTrackDefinition> ColumnTracks { get; } = [];

    /// <summary>The cell definitions, always sorted by row and then column.</summary>
    public ObservableCollection<GridCellDefinition> Cells { get; } = [];

    /// <summary>Which cell holds each child control, in child order.</summary>
    public ObservableCollection<GridChildAssignment> Assignments { get; } = [];

    /// <summary>Controls waiting for a cell, in child order.</summary>
    public ObservableCollection<GridChildAssignment> UnassignedControls { get; } = [];

    public IRelayCommand AddCellCommand { get; }
    public IRelayCommand<GridCellDefinition> RemoveCellCommand { get; }

    public int RowCount
    {
        get => _rowCount;
        set
        {
            CheckCount(value, "Rows");
            if (SetProperty(ref _rowCount, value)) ResizeTracks(RowTracks, value, true);
        }
    }

    public int ColumnCount
    {
        get => _columnCount;
        set
        {
            CheckCount(value, "Columns");
            if (SetProperty(ref _columnCount, value)) ResizeTracks(ColumnTracks, value, false);
        }
    }

    public bool EqualRowHeights
    {
        get => _equalRowHeights;
        set { if (SetProperty(ref _equalRowHeights, value)) GridFields.First(item => item.Binding == Bindings[nameof(EqualRowHeights)]).Refresh(); }
    }
    public bool EqualColumnWidths
    {
        get => _equalColumnWidths;
        set { if (SetProperty(ref _equalColumnWidths, value)) GridFields.First(item => item.Binding == Bindings[nameof(EqualColumnWidths)]).Refresh(); }
    }
    public bool ShowGrid { get => _showGrid; set => SetProperty(ref _showGrid, value); }
    public bool ShowCellBorders { get => _showCellBorders; set => SetProperty(ref _showCellBorders, value); }

    public int EffectiveRowCount => Count(nameof(RowCount), _rowCount);
    public int EffectiveColumnCount => Count(nameof(ColumnCount), _columnCount);
    public bool EffectiveEqualRowHeights => Bindings[nameof(EqualRowHeights)].Effective is bool on ? on : _equalRowHeights;
    public bool EffectiveEqualColumnWidths => Bindings[nameof(EqualColumnWidths)].Effective is bool on ? on : _equalColumnWidths;
    public bool EffectiveShowGrid => Bindings[nameof(ShowGrid)].Effective is bool on ? on : _showGrid;
    public bool EffectiveShowCellBorders => Bindings[nameof(ShowCellBorders)].Effective is bool on ? on : _showCellBorders;
    public IReadOnlyList<GridLength?> EffectiveRowSizes => RowTracks.Select(track => track.EffectiveLength).ToArray();
    public IReadOnlyList<GridLength?> EffectiveColumnSizes => ColumnTracks.Select(track => track.EffectiveLength).ToArray();

    private static void CheckCount(int value, string name)
    {
        if (value < 1 || value > MaxTracks) throw new ArgumentOutOfRangeException(name, $"{name} must be between 1 and {MaxTracks}.");
    }

    private static int ParseCount(string text) =>
        int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : throw new FormatException($"Enter a whole number from 1 to {MaxTracks}.");

    private int Count(string name, int literal)
    {
        var binding = Bindings[name];
        return binding.PropertyName.Length > 0 && binding.Effective is double number && double.IsFinite(number) && Math.Round(number) >= 1 && Math.Round(number) <= MaxTracks
            ? (int)Math.Round(number) : literal;
    }

    internal BaseControlVariabeleBinding NewBinding(string name, BaseControlVariabeleKind kind, Func<object> literal) => CreateUnregisteredBinding(name, kind, literal);

    private GridTrackDefinition NewTrack(int index, bool rows) => new(this, rows ? $"Row {index + 1} height" : $"Column {index + 1} width",
        () => OnPropertyChanged(rows ? nameof(EffectiveRowSizes) : nameof(EffectiveColumnSizes)), () => TracksChanged(rows));

    private void ResizeTracks(ObservableCollection<GridTrackDefinition> tracks, int count, bool rows)
    {
        while (tracks.Count > count) tracks.RemoveAt(tracks.Count - 1);
        while (tracks.Count < count) tracks.Add(NewTrack(tracks.Count, rows));
        TracksChanged(rows);
    }

    private void TracksChanged(bool rows)
    {
        OnPropertyChanged(rows ? nameof(EffectiveRowSizes) : nameof(EffectiveColumnSizes));
        RaiseDocumentDataChanged();
    }

    protected override void BindingResolved(string name)
    {
        base.BindingResolved(name);
        switch (name)
        {
            case nameof(RowCount): OnPropertyChanged(nameof(EffectiveRowCount)); foreach (var cell in Cells) cell.RaiseGridSizeChanged(); break;
            case nameof(ColumnCount): OnPropertyChanged(nameof(EffectiveColumnCount)); foreach (var cell in Cells) cell.RaiseGridSizeChanged(); break;
            case nameof(EqualRowHeights): OnPropertyChanged(nameof(EffectiveEqualRowHeights)); break;
            case nameof(EqualColumnWidths): OnPropertyChanged(nameof(EffectiveEqualColumnWidths)); break;
            case nameof(ShowGrid): OnPropertyChanged(nameof(EffectiveShowGrid)); break;
            case nameof(ShowCellBorders): OnPropertyChanged(nameof(EffectiveShowCellBorders)); break;
        }
    }

    private (int Row, int Column) FindFreeSlot()
    {
        for (var column = 0; column < Math.Min(EffectiveColumnCount, MaxTracks); column++)
            for (var row = 0; row < Math.Min(EffectiveRowCount, MaxTracks); row++)
                if (!Cells.Any(cell => row >= cell.Row && row < cell.Row + cell.RowSpan && column >= cell.Column && column < cell.Column + cell.ColumnSpan))
                    return (row, column);
        return (0, 0);
    }

    /// <summary>Adds a cell and gives it any controls that have no cell yet.</summary>
    public GridCellDefinition AddCell(int row, int column)
    {
        var cell = new GridCellDefinition(this, row, column);
        Cells.Add(cell);
        SortCells();
        foreach (var assignment in Assignments.Where(item => item.Cell is null)) assignment.SetCell(cell);
        SyncCellChildren();
        RaiseDocumentDataChanged();
        return cell;
    }

    /// <summary>Removes a cell; its controls move to the first remaining cell, or wait without a cell.</summary>
    public void RemoveCell(GridCellDefinition cell)
    {
        if (!Cells.Contains(cell)) return;
        Cells.Remove(cell);
        var fallback = Cells.FirstOrDefault();
        foreach (var assignment in Assignments.Where(item => ReferenceEquals(item.Cell, cell))) assignment.SetCell(fallback);
        cell.Children.Clear();
        cell.ControlAssignments.Clear();
        SyncCellChildren();
        RaiseDocumentDataChanged();
    }

    internal void CellChanged(GridCellDefinition cell, bool resort)
    {
        if (resort) SortCells();
        RaiseDocumentDataChanged();
    }

    private void SortCells()
    {
        var sorted = Cells.OrderBy(cell => cell.Row).ThenBy(cell => cell.Column).ToList();
        for (var i = 0; i < sorted.Count; i++)
        {
            var current = Cells.IndexOf(sorted[i]);
            if (current != i) Cells.Move(current, i);
        }
    }

    bool ICellDropTarget.ContainsCell(object cell) => cell is GridCellDefinition definition && Cells.Contains(definition);

    bool ICellPositionDropTarget.ContainsPosition(int row, int column) =>
        row >= 0 && row < EffectiveRowCount && column >= 0 && column < EffectiveColumnCount;

    object ICellPositionDropTarget.GetOrCreateCell(int row, int column)
    {
        if (!((ICellPositionDropTarget)this).ContainsPosition(row, column)) throw new ArgumentOutOfRangeException(nameof(row), "The destination must be inside the grid.");
        return Cells.FirstOrDefault(cell => row >= cell.EffectiveRow && row < cell.EffectiveRow + cell.EffectiveRowSpan &&
            column >= cell.EffectiveColumn && column < cell.EffectiveColumn + cell.EffectiveColumnSpan) ?? AddCell(row, column);
    }

    void ICellDropTarget.PlaceInCell(TreeItemNode child, object cell)
    {
        if (cell is not GridCellDefinition definition || !Cells.Contains(definition)) return;
        var assignment = Assignments.FirstOrDefault(item => ReferenceEquals(item.Node, child));
        if (assignment is not null) assignment.Cell = definition;
    }

    internal void AssignmentChanged()
    {
        SyncCellChildren();
        RaiseDocumentDataChanged();
    }

    private void SyncCellChildren()
    {
        foreach (var cell in Cells)
        {
            var wanted = Assignments.Where(item => ReferenceEquals(item.Cell, cell)).ToList();
            SyncCollection(cell.Children, wanted.Select(item => item.Node).ToList());
            SyncCollection(cell.ControlAssignments, wanted);
        }
        SyncCollection(UnassignedControls, Assignments.Where(item => item.Cell is null).ToList());
    }

    private static void SyncCollection<T>(ObservableCollection<T> collection, IReadOnlyList<T> wanted)
    {
        for (int i = collection.Count - 1; i >= 0; i--)
            if (!wanted.Contains(collection[i])) collection.RemoveAt(i);
        for (int i = 0; i < wanted.Count; i++)
        {
            if (i < collection.Count && EqualityComparer<T>.Default.Equals(collection[i], wanted[i])) continue;
            int existing = collection.IndexOf(wanted[i]);
            if (existing >= 0) collection.Move(existing, i);
            else collection.Insert(i, wanted[i]);
        }
    }

    private GridChildAssignment NewAssignment(TreeItemNode node, GridCellDefinition? inherited = null)
    {
        var cell = inherited;
        if (cell is null)
        {
            if (_pendingCells.Count > 0)
            {
                cell = _pendingCells.Dequeue();
                if (cell is not null && !Cells.Contains(cell)) cell = Cells.FirstOrDefault();
            }
            else cell = Cells.FirstOrDefault();
        }
        return new GridChildAssignment(this, node, cell);
    }

    private void OnChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add:
                for (var i = 0; i < e.NewItems!.Count; i++) Assignments.Insert(e.NewStartingIndex + i, NewAssignment((TreeItemNode)e.NewItems[i]!));
                break;
            case NotifyCollectionChangedAction.Remove:
                for (var i = 0; i < e.OldItems!.Count; i++) Assignments.RemoveAt(e.OldStartingIndex);
                break;
            case NotifyCollectionChangedAction.Replace:
                for (var i = 0; i < e.NewItems!.Count; i++) Assignments[e.NewStartingIndex + i] = NewAssignment((TreeItemNode)e.NewItems[i]!, Assignments[e.NewStartingIndex + i].Cell);
                break;
            case NotifyCollectionChangedAction.Move:
                for (var i = 0; i < e.NewItems!.Count; i++) Assignments.Move(e.OldStartingIndex, e.NewStartingIndex);
                break;
            default:
                var previous = Assignments.ToDictionary(item => item.Node);
                Assignments.Clear();
                foreach (var child in Children) Assignments.Add(previous.TryGetValue(child, out var kept) ? kept : NewAssignment(child));
                break;
        }
        SyncCellChildren();
        RaiseDocumentDataChanged();
    }

    private IEnumerable<(string Label, BaseControlVariabeleBinding Binding)> DynamicBindings() =>
        RowTracks.Select(track => (track.Label, track.Binding))
            .Concat(ColumnTracks.Select(track => (track.Label, track.Binding)))
            .Concat(Cells.SelectMany(cell => cell.Fields.Select(field => ($"Cell {cell.Label}: {field.Label}", field.Binding))));

    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences().Concat(DynamicBindings().Where(item => item.Binding.PropertyName.Length > 0).Select(item => new VariabeleReference(item.Binding.PropertyName, item.Label))),
        name => VariabeleBinding.GetRootName(_variables, name));

    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (_attached) return;
        _attached = true;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnGridVariableChanged;
        foreach (var (_, binding) in DynamicBindings()) binding.NotifyResolved();
    }

    public override void OnDocumentItemDetached()
    {
        base.OnDocumentItemDetached();
        if (!_attached) return;
        _attached = false;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged -= OnGridVariableChanged;
    }

    private void OnGridVariableChanged(object? sender, VariableChanged change)
    {
        var version = Volatile.Read(ref _version);
        void Apply()
        {
            if (!_attached || version != Volatile.Read(ref _version)) return;
            foreach (var (_, binding) in DynamicBindings().ToList())
                if (VariabeleBinding.IsAffected(binding.PropertyName, change.Name)) binding.NotifyResolved();
        }
        if (_dispatcher.CheckAccess()) Apply(); else _dispatcher.BeginInvoke(new Action(Apply));
    }

    private sealed record TrackSettings(string Size, string? Source);

    private sealed record Settings(
        JsonElement Base, int RowCount, int ColumnCount, bool EqualRowHeights, bool EqualColumnWidths, bool ShowGrid,
        List<TrackSettings> Rows, List<TrackSettings> Columns, List<GridCellSettings> Cells, List<int> ChildCells, bool ShowCellBorders = true);

    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(
        base.SaveDocumentData(), RowCount, ColumnCount, EqualRowHeights, EqualColumnWidths, ShowGrid,
        RowTracks.Select(SaveTrack).ToList(), ColumnTracks.Select(SaveTrack).ToList(), Cells.Select(cell => cell.Save()).ToList(),
        Assignments.Select(item => item.Cell is null ? -1 : Cells.IndexOf(item.Cell)).ToList(), ShowCellBorders));

    private static TrackSettings SaveTrack(GridTrackDefinition track) => new(track.Size, track.Binding.PropertyName.Length > 0 ? track.Binding.PropertyName : null);

    private List<GridTrackDefinition> LoadTracks(List<TrackSettings>? saved, int count, bool rows)
    {
        if (saved is null || saved.Count > count || saved.Any(item => item is null || item.Size is null || (item.Source is not null && string.IsNullOrWhiteSpace(item.Source))))
            throw new InvalidDataException("Invalid grid track sizes.");
        var tracks = new List<GridTrackDefinition>();
        for (var i = 0; i < count; i++)
        {
            var track = NewTrack(i, rows);
            if (i < saved.Count)
            {
                try { track.Load(saved[i].Size, saved[i].Source); }
                catch (InvalidOperationException exception) { throw new InvalidDataException("Invalid grid track size.", exception); }
            }
            tracks.Add(track);
        }
        return tracks;
    }

    public override void LoadDocumentData(JsonElement data)
    {
        Settings saved;
        try { saved = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid grid settings."); }
        catch (JsonException exception) { throw new InvalidDataException("Invalid grid settings.", exception); }
        if (saved.Base.ValueKind != JsonValueKind.Object || saved.RowCount is < 1 or > MaxTracks || saved.ColumnCount is < 1 or > MaxTracks ||
            saved.Cells is null || saved.ChildCells is null || saved.Cells.Any(cell => cell is null))
            throw new InvalidDataException("Invalid grid size or cells.");
        var rows = LoadTracks(saved.Rows, saved.RowCount, true);
        var columns = LoadTracks(saved.Columns, saved.ColumnCount, false);
        var cells = new List<GridCellDefinition>();
        foreach (var settings in saved.Cells)
        {
            var cell = new GridCellDefinition(this, 0, 0);
            cell.Load(settings);
            cells.Add(cell);
        }
        if (saved.ChildCells.Any(index => index < -1 || index >= cells.Count)) throw new InvalidDataException("Invalid grid child cell.");

        base.LoadDocumentData(saved.Base);
        _rowCount = saved.RowCount;
        _columnCount = saved.ColumnCount;
        _equalRowHeights = saved.EqualRowHeights;
        _equalColumnWidths = saved.EqualColumnWidths;
        _showGrid = saved.ShowGrid;
        _showCellBorders = saved.ShowCellBorders;
        RowTracks.Clear();
        foreach (var track in rows) RowTracks.Add(track);
        ColumnTracks.Clear();
        foreach (var track in columns) ColumnTracks.Add(track);
        Cells.Clear();
        foreach (var cell in cells) Cells.Add(cell);

        // Children attach after their parent's data is loaded, so surplus assignments wait for them.
        _pendingCells.Clear();
        for (var i = 0; i < saved.ChildCells.Count; i++)
        {
            var cell = saved.ChildCells[i] < 0 ? null : cells[saved.ChildCells[i]];
            if (i < Assignments.Count) Assignments[i].SetCell(cell);
            else _pendingCells.Enqueue(cell);
        }
        for (var i = saved.ChildCells.Count; i < Assignments.Count; i++) Assignments[i].SetCell(cells.FirstOrDefault());
        SortCells();
        SyncCellChildren();

        foreach (var name in new[] { nameof(RowCount), nameof(ColumnCount), nameof(EqualRowHeights), nameof(EqualColumnWidths), nameof(ShowGrid), nameof(ShowCellBorders),
            nameof(EffectiveRowSizes), nameof(EffectiveColumnSizes) })
            OnPropertyChanged(name);
        foreach (var field in GridFields) field.Refresh();
        foreach (var cell in cells) cell.RaiseGridSizeChanged();
        RaiseDocumentDataChanged();
    }

    public override TreeItemNode Copy()
    {
        var copy = new GridControlViewModel(_variables);
        copy.LoadDocumentData(SaveDocumentData());
        return Copy(copy);
    }
}

/// <summary>Places a child control of the grid in one of its cells.</summary>
public sealed class GridChildAssignment : ObservableObject
{
    private readonly GridControlViewModel _owner;
    private GridCellDefinition? _cell;

    internal GridChildAssignment(GridControlViewModel owner, TreeItemNode node, GridCellDefinition? cell)
    {
        _owner = owner;
        Node = node;
        _cell = cell;
    }

    public TreeItemNode Node { get; }

    public GridCellDefinition? Cell
    {
        get => _cell;
        set
        {
            // A ComboBox reports null while its cell list is reordered; that must not erase the assignment.
            if (value is null && _cell is not null && _owner.Cells.Contains(_cell))
            {
                OnPropertyChanged();
                return;
            }
            if (SetProperty(ref _cell, value)) _owner.AssignmentChanged();
        }
    }

    internal void SetCell(GridCellDefinition? cell) => SetProperty(ref _cell, cell, nameof(Cell));
}
