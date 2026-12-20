using System.Diagnostics;
using FlexibleHMI.DocumentModel;
using VariabeleManager.Interfaces;

namespace VuMeter.Maui;

/// <summary>Reusable live MAUI control for a saved multi-channel VU meter.</summary>
public sealed class VuMeterControl : ContentView
{
    public static readonly BindableProperty ModelProperty = BindableProperty.Create(nameof(Model), typeof(VuMeterModel), typeof(VuMeterControl), propertyChanged: OnModelChanged);
    public static readonly BindableProperty VariablesProperty = BindableProperty.Create(nameof(Variables), typeof(IVariableHandler), typeof(VuMeterControl), propertyChanged: OnVariablesChanged);
    public static readonly BindableProperty DisplayHeightProperty = BindableProperty.Create(nameof(DisplayHeight), typeof(double), typeof(VuMeterControl), 240d, validateValue: (_, value) => value is double height && double.IsFinite(height) && height > 0, propertyChanged: OnDisplayHeightChanged);

    private readonly VuMeterDrawable _drawable = new();
    private readonly GraphicsView _display;
    private readonly Label _status;
    private readonly IDispatcherTimer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<PeakState> _peaks = [];
    private bool _running;
    private double _lastTick;

    public VuMeterControl()
    {
        _display = new GraphicsView { Drawable = _drawable, HeightRequest = DisplayHeight };
        _status = new Label { FontSize = 12, TextColor = Colors.DarkRed };
        Content = new VerticalStackLayout { Spacing = 4, Children = { _status, _display } };
        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(50);
        _timer.IsRepeating = true;
        _timer.Tick += OnTick;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public VuMeterControl(VuMeterModel model, IVariableHandler variables, double displayHeight = 240) : this()
    {
        Model = model ?? throw new ArgumentNullException(nameof(model));
        Variables = variables ?? throw new ArgumentNullException(nameof(variables));
        DisplayHeight = displayHeight;
    }

    public VuMeterModel? Model { get => (VuMeterModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public IVariableHandler? Variables { get => (IVariableHandler?)GetValue(VariablesProperty); set => SetValue(VariablesProperty, value); }
    public double DisplayHeight { get => (double)GetValue(DisplayHeightProperty); set => SetValue(DisplayHeightProperty, value); }
    public event EventHandler? SnapshotChanged;
    public VuMeterSnapshot? Snapshot => _drawable.Snapshot;

    private static void OnModelChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var control = (VuMeterControl)bindable;
        control._peaks.Clear();
        control.Refresh(0);
    }

    private static void OnVariablesChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var control = (VuMeterControl)bindable;
        if (control._running)
        {
            if (oldValue is IVariableHandler oldVariables) oldVariables.VariableChanged -= control.OnVariableChanged;
            if (newValue is IVariableHandler newVariables) newVariables.VariableChanged += control.OnVariableChanged;
        }
        control.Refresh(0);
    }

    private static void OnDisplayHeightChanged(BindableObject bindable, object oldValue, object newValue) => ((VuMeterControl)bindable)._display.HeightRequest = (double)newValue;

    private void OnLoaded(object? sender, EventArgs e)
    {
        if (_running) return;
        _running = true;
        if (Variables is { } variables) variables.VariableChanged += OnVariableChanged;
        _lastTick = _clock.Elapsed.TotalSeconds;
        _timer.Start();
        Refresh(0);
    }

    private void OnUnloaded(object? sender, EventArgs e)
    {
        if (!_running) return;
        _running = false;
        if (Variables is { } variables) variables.VariableChanged -= OnVariableChanged;
        _timer.Stop();
    }

    private void OnVariableChanged(object? sender, VariableChanged e) =>
        MainThread.BeginInvokeOnMainThread(() => { if (_running) Refresh(0); });

    private void OnTick(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double elapsed = Math.Max(0, now - _lastTick);
        _lastTick = now;
        Refresh(elapsed);
    }

    private void Refresh(double elapsedSeconds)
    {
        if (Model is not { } model || Variables is null) return;
        var snapshot = model.Read();
        while (_peaks.Count < snapshot.Channels.Count) _peaks.Add(new PeakState());
        if (_peaks.Count > snapshot.Channels.Count) _peaks.RemoveRange(snapshot.Channels.Count, _peaks.Count - snapshot.Channels.Count);
        var channels = snapshot.Channels.Select((channel, index) =>
        {
            _peaks[index].Update(channel, elapsedSeconds);
            return channel with { PeakLevel = _peaks[index].Level, PeakRows = _peaks[index].GetLedRows(channel, snapshot.Segments) };
        }).ToArray();
        _drawable.Snapshot = snapshot with { Channels = channels };
        var messages = snapshot.Status.Concat(snapshot.Channels.SelectMany(channel => channel.Status.Select(message => $"{channel.Name}: {message}"))).Distinct().ToArray();
        _status.Text = string.Join(Environment.NewLine, messages);
        _status.IsVisible = messages.Length > 0;
        _display.Invalidate();
        SnapshotChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class PeakState
    {
        private sealed class FallingPeak(double position, double hold, int speedSlot)
        {
            public double Position = position;
            public double Anchor = position;
            public double HoldRemaining = hold;
            public int SpeedSlot = speedSlot;
            public double Spread;
        }

        private readonly List<FallingPeak> _additionalPeaks = [];
        private double _holdRemaining, _peakAnchor, _peakSpread, _liveLevel;
        private bool _rising;
        public double Level { get; private set; }

        public void Update(VuMeterChannelSnapshot channel, double elapsed)
        {
            double previousLevel = _liveLevel;
            _liveLevel = channel.Level;
            int extraLimit = channel.PeakCount - 1;
            while (_additionalPeaks.Count > extraLimit) _additionalPeaks.RemoveAt(0);
            if (!channel.ShowPeak)
            {
                Level = channel.Level;
                _peakAnchor = channel.Level;
                _peakSpread = 0;
                _holdRemaining = 0;
                _rising = false;
                _additionalPeaks.Clear();
                return;
            }
            foreach (var marker in _additionalPeaks)
            {
                double fallingTime = Math.Max(0, elapsed - marker.HoldRemaining);
                marker.HoldRemaining = Math.Max(0, marker.HoldRemaining - elapsed);
                marker.Position = Math.Max(channel.Level, marker.Position - (channel.PeakFallSpeed + marker.SpeedSlot * channel.PeakFallSpeedIncrement) * fallingTime);
                marker.Spread = Math.Min(1, marker.Spread + channel.PeakLedSpeedIncrement * fallingTime);
            }
            _additionalPeaks.RemoveAll(marker => marker.Position <= channel.Level);
            if (channel.Level < previousLevel && _rising && previousLevel > 0 && previousLevel < Level && extraLimit > 0)
            {
                if (_additionalPeaks.Count == extraLimit) _additionalPeaks.RemoveAt(0);
                int slot = Enumerable.Range(1, 15).First(candidate => _additionalPeaks.All(marker => marker.SpeedSlot != candidate));
                _additionalPeaks.Add(new FallingPeak(previousLevel, channel.PeakHoldSeconds, slot));
            }
            if (channel.Level > previousLevel) _rising = true;
            else if (channel.Level < previousLevel) _rising = false;
            if (channel.Level >= Level)
            {
                Level = channel.Level;
                _peakAnchor = Level;
                _peakSpread = 0;
                _holdRemaining = channel.PeakHoldSeconds;
            }
            else
            {
                double fallingTime = Math.Max(0, elapsed - _holdRemaining);
                _holdRemaining = Math.Max(0, _holdRemaining - elapsed);
                Level = Math.Max(channel.Level, Level - channel.PeakFallSpeed * fallingTime);
                _peakSpread = Math.Min(1, _peakSpread + channel.PeakLedSpeedIncrement * fallingTime);
                if (Level <= channel.Level) { _peakAnchor = channel.Level; _peakSpread = 0; }
            }
        }

        public IReadOnlyList<int> GetLedRows(VuMeterChannelSnapshot channel, int segments)
        {
            if (!channel.ShowPeak) return Array.Empty<int>();
            var rows = new List<int>();
            if (Level > 0) AddRows(Rows(Level, _peakAnchor), _peakSpread);
            foreach (var marker in _additionalPeaks) AddRows(Rows(marker.Position, marker.Anchor), marker.Spread);
            return rows.Distinct().ToArray();

            int Rows(double position, double anchor)
            {
                if (position <= 0) return 0;
                int step = channel.PeakFallRows;
                if (step == 1) return Math.Clamp((int)Math.Ceiling(position * segments - 1e-9), 1, segments);
                int start = Math.Clamp((int)Math.Ceiling(anchor * segments - 1e-9), 1, segments);
                int drops = (int)Math.Floor((anchor - position) * segments / step + 1e-9);
                return Math.Clamp(start - drops * step, 1, segments);
            }

            void AddRows(int peakRow, double spread)
            {
                int step = channel.PeakFallRows;
                int thickness = Math.Min(segments, channel.PeakThickness);
                for (int index = 0; index < thickness; index++)
                {
                    int drop = (int)Math.Floor(index * spread * segments / step + 1e-9) * step;
                    int row = peakRow - index - drop;
                    if (row <= 0) break;
                    rows.Add(row);
                }
            }
        }
    }
}

internal sealed class VuMeterDrawable : IDrawable
{
    public VuMeterSnapshot? Snapshot { get; set; }

    public void Draw(ICanvas canvas, RectF bounds)
    {
        if (Snapshot is not { } snapshot || bounds.Width <= 0 || bounds.Height <= 0) return;
        canvas.SaveState();
        canvas.ClipRectangle(bounds);
        float column = bounds.Width / snapshot.Channels.Count;
        float labelHeight = snapshot.Channels.Any(channel => channel.Name.Length > 0) ? Math.Min(18, bounds.Height / 4) : 0;
        float height = bounds.Height - labelHeight;
        for (int i = 0; i < snapshot.Channels.Count; i++)
        {
            var channel = snapshot.Channels[i];
            float gap = Math.Min(4, column / 4), width = Math.Max(0, column - gap), cell = height / snapshot.Segments, ledGap = Math.Min(2, cell / 4);
            int lit = (int)Math.Ceiling(channel.Level * snapshot.Segments - 1e-9);
            var peakRows = channel.PeakRows.ToHashSet();
            for (int row = 1; row <= snapshot.Segments; row++)
            {
                var color = channel.Gradient.Count == 0 ? ToMauiColor(channel.Color) : Gradient(channel.Gradient, snapshot.Segments == 1 ? 0 : (double)(row - 1) / (snapshot.Segments - 1));
                bool on = row <= lit || peakRows.Contains(row);
                float dim = on ? 1 : .2f;
                canvas.FillColor = Color.FromRgba((int)(color.Red * 255 * dim), (int)(color.Green * 255 * dim), (int)(color.Blue * 255 * dim), (int)(color.Alpha * 255));
                float ledHeight = Math.Max(0, cell - ledGap);
                canvas.FillRoundedRectangle(bounds.X + i * column + gap / 2, bounds.Y + height - row * cell + ledGap / 2, width, ledHeight, Math.Min(width, ledHeight) / 2);
            }
            if (channel.Name.Length > 0 && labelHeight > 1)
            {
                canvas.FontColor = Color.FromRgba(channel.Color.R, channel.Color.G, channel.Color.B, channel.Color.A);
                canvas.FontSize = Math.Min(11, labelHeight);
                canvas.DrawString(channel.Name, bounds.X + i * column, bounds.Y + height, column, labelHeight, HorizontalAlignment.Center, VerticalAlignment.Center, TextFlow.ClipBounds);
            }
        }
        canvas.RestoreState();
    }

    private static Color Gradient(IReadOnlyList<VuMeterStop> stops, double position)
    {
        if (position < stops[0].Level) return ToMauiColor(stops[0].Color);
        int lower = 0;
        while (lower + 1 < stops.Count && stops[lower + 1].Level <= position) lower++;
        if (lower == stops.Count - 1) return ToMauiColor(stops[lower].Color);
        var a = stops[lower];
        var b = stops[lower + 1];
        double fraction = (position - a.Level) / (b.Level - a.Level);
        byte Blend(byte x, byte y) => (byte)Math.Round(x + (y - x) * fraction);
        return Color.FromRgba(Blend(a.Color.R, b.Color.R), Blend(a.Color.G, b.Color.G), Blend(a.Color.B, b.Color.B), Blend(a.Color.A, b.Color.A));
    }

    private static Color ToMauiColor(System.Drawing.Color color) => Color.FromRgba(color.R, color.G, color.B, color.A);
}
