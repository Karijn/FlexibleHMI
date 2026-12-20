using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ColorPicker;
using Controls.UI;
using FlexibleHMI.Interfaces;
using Inputs.UI.Potmeter;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager;
using VUMeter.UI;

internal static class Program
{
    static object? Get(object o, string name) => o.GetType().GetProperty(name)!.GetValue(o);
    static void Set(object o, string name, object value) => o.GetType().GetProperty(name)!.SetValue(o, value);
    static void Check(bool value, string message)
    {
        if (!value)
            throw new Exception(message);
    }
    static void Pump()
    {
        var f = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => f.Continue = false));
        Dispatcher.PushFrame(f);
    }
    static void PumpFor(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
    static IEnumerable<DependencyObject> Descendants(DependencyObject o)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
        {
            var c = VisualTreeHelper.GetChild(o, i);
            yield return c;
            foreach (var child in Descendants(c))
                yield return child;
        }
    }
    static object New(string name, VariableHandler vars) => Activator.CreateInstance(typeof(XYPlot).Assembly.GetType("VUMeter.UI." + name, true)!, vars)!;
    static void CheckPotentiometerColors(Window window, VariableHandler vars)
    {
        var viewModelType = typeof(PotentiometerView).Assembly.GetType("Inputs.UI.Potmeter.PotentiometerViewModel", true)!;
        var model = Activator.CreateInstance(viewModelType, vars)!;
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        Set(model, "PropertyName", "left");
        var details = new PotentiometerDetails { DataContext = model };
        var view = new PotentiometerView { DataContext = model };
        var panel = new StackPanel();
        panel.Children.Add(details);
        panel.Children.Add(view);
        window.Content = panel;
        Pump();

        var picker = (PortableColorPicker)details.FindName("ColorPicker");
        var borderPicker = (PortableColorPicker)details.FindName("BorderColorPicker");
        var dial = Descendants(view).OfType<PotentiometerControl>().Single();
        Check(picker.SelectedColor == (Color)Get(model, "ForeColor")! && picker.SecondaryColor == (Color)Get(model, "BackColor")!, "picker initial colors");
        Check(borderPicker.SelectedColor == (Color)Get(model, "BorderColor")!, "border picker initial color");
        int dirty = 0;
        ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
        picker.SetCurrentValue(PortableColorPicker.SelectedColorProperty, Colors.Gold);
        picker.SetCurrentValue(PortableColorPicker.SecondaryColorProperty, Colors.Purple);
        borderPicker.SetCurrentValue(PortableColorPicker.SelectedColorProperty, Colors.Orange);
        Pump();
        Check((Color)Get(model, "ForeColor")! == Colors.Gold && (Color)Get(model, "BackColor")! == Colors.Purple && (Color)Get(model, "BorderColor")! == Colors.Orange && dirty == 3, "pickers update persisted colors");
        Check(dial.ForeColor == Colors.Gold && dial.BackColor == Colors.Purple && dial.BorderColor == Colors.Orange, "pickers update dial colors");
        var drawing = VisualTreeHelper.GetDrawing(dial);
        Check(drawing.Children.OfType<GeometryDrawing>().Any(item => item.Pen?.Brush is SolidColorBrush brush && brush.Color == Colors.Gold), "foreground redraws dial pointer");
        Check(drawing.Children.OfType<GeometryDrawing>().Any(item => item.Geometry is EllipseGeometry && item.Pen?.Brush is SolidColorBrush brush && brush.Color == Colors.Orange), "border redraws dial outline");
        Set(model, "ForeColor", Colors.Coral);
        Set(model, "BackColor", Colors.Teal);
        Set(model, "BorderColor", Colors.Navy);
        Pump();
        Check(picker.SelectedColor == Colors.Coral && picker.SecondaryColor == Colors.Teal && borderPicker.SelectedColor == Colors.Navy, "external color changes update pickers");
        var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
        var copy = ((TreeItemNode)model).Copy();
        Check(((ITreeItemDocumentData)copy).SaveDocumentData().GetRawText() == saved.GetRawText(), "potentiometer colors survive save and copy");
        Set(model, "BorderColor", Colors.Red);
        ((ITreeItemDocumentData)model).LoadDocumentData(saved);
        Pump();
        Check((Color)Get(model, "BorderColor")! == Colors.Navy && borderPicker.SelectedColor == Colors.Navy && dial.BorderColor == Colors.Navy, "saved border color restores picker and dial");
        ((IDocumentItemDetached)model).OnDocumentItemDetached();
    }
    static void CheckLedBar(VariableHandler vars)
    {
        vars.Set("level", 0d);
        var services = new ServiceCollection();
        services.AddSingleton<VariabeleManager.Interfaces.IVariableHandler>(vars);
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        services.AddSingleton(resources);
        var registrator = new AddinRegistrator();
        registrator.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        registrator.InitializeAddIn(provider, new DataTemplateManager(resources));
        var model = provider.GetRequiredKeyedService<TreeItemNode>("ledbar-vumeter");
        Check(provider.GetRequiredKeyedService<TreeItemOption>("ledbar-vumeter") is not null, "LED bar creation registered");
        var registrations = provider.GetServices<ViewTemplateRegistration>().Where(item => item.ViewModelType == model.GetType()).ToArray();
        Check(registrations.Length == 2 && registrations.Any(item => item.View == ViewKind.MainView && item.Template.LoadContent() is LedBarDetails) && registrations.Any(item => item.View == ViewKind.DetailsView && ReferenceEquals(item.Template, resources["DefaultDetailsTemplate"])), "LED bar panel contains settings without a display preview");
        Check(Application.Current.Resources[new DataTemplateKey(model.GetType())] is DataTemplate documentTemplate && documentTemplate.LoadContent() is LedBarView, "LED bar remains available as a document view");
        var life = (IDocumentItemDetached)model;
        life.OnDocumentItemReattached();
        Set(model, "PropertyName", "level");
        Set(model, "FadeMilliseconds", 0d);
        Check((int)Get(model, "SegmentCount")! == 10 && (int)Get(model, "LitSegments")! == 0, "LED bar defaults and minimum");
        int dirty = 0;
        ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
        vars.Set("level", 9.99);
        Check((int)Get(model, "LitSegments")! == 0, "below first threshold");
        vars.Set("level", 10d);
        Check((int)Get(model, "LitSegments")! == 1, "first threshold");
        vars.Set("level", 50d);
        Check((int)Get(model, "LitSegments")! == 5 && dirty == 0, "half scale and live updates do not dirty document");
        var view = new LedBarView { DataContext = model };
        var details = new LedBarDetails { DataContext = model };
        var window = new Window { Width = 400, Height = 400, Content = view, ShowInTaskbar = false };
        window.Show();
        Pump();
        var bar = Descendants(view).OfType<LedBarDisplay>().Single();
        var rectangles = VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().ToArray();
        Check(rectangles.Length == 10 && rectangles.Count(item => item.Brush is SolidColorBrush brush && brush.Color == Colors.LimeGreen) == 5, "LED bar draws five of ten rows");
        Check(rectangles.Take(5).All(item => item.Brush is SolidColorBrush brush && brush.Color == Colors.LimeGreen) && rectangles.Skip(5).All(item => item.Brush == Brushes.DarkGreen), "LED bar fills bottom up");
        vars.Set("level", 200d);
        Check((int)Get(model, "LitSegments")! == 10 && ((string)Get(model, "Status")!).Contains("clamped"), "high value clamps");
        vars.Set("level", -1);
        Check((int)Get(model, "LitSegments")! == 0, "integer value clamps low");
        Set(model, "SegmentCount", 2000);
        vars.Set("level", 25d);
        Check((int)Get(model, "LitSegments")! == 500 && dirty == 1, "large segment count and configuration dirty state");
        Pump();
        Check(VisualTreeHelper.GetDrawing(bar).Children.Count < 2000, "large counts aggregate at screen resolution");
        var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
        var copy = model.Copy();
        Check(((ITreeItemDocumentData)copy).SaveDocumentData().GetRawText() == saved.GetRawText(), "LED bar copy persists settings");
        Set(model, "SegmentCount", 7);
        ((ITreeItemDocumentData)model).LoadDocumentData(saved);
        Check((int)Get(model, "SegmentCount")! == 2000 && (int)Get(model, "LitSegments")! == 500, "LED bar settings restore");
        Set(model, "Minimum", 100d);
        Check((int)Get(model, "LitSegments")! == 0 && ((string)Get(model, "Status")!).Contains("Minimum"), "invalid range is reported");
        Set(model, "Minimum", 0d);
        vars.Set("level", double.NaN);
        Check((int)Get(model, "LitSegments")! == 0 && ((string)Get(model, "Status")!).Contains("unavailable"), "non-finite property reported");
        vars.Remove("level");
        Check(((string)Get(model, "PropertyName")!) == "level" && ((string)Get(model, "Status")!).Contains("unavailable"), "missing property retained");
        vars.Set("level", 25d);
        life.OnDocumentItemDetached();
        vars.Set("level", 50d);
        Check((int)Get(model, "LitSegments")! == 500, "detached LED bar ignores updates");
        life.OnDocumentItemReattached();
        Check((int)Get(model, "LitSegments")! == 1000, "reattached LED bar refreshes");
        var editsBefore = dirty;
        Task.Run(() => vars.Set("level", 75d)).GetAwaiter().GetResult();
        Pump();
        Check((int)Get(model, "LitSegments")! == 1500 && dirty == editsBefore, "worker thread update delivered without dirtying document");
        Set(model, "SegmentCount", int.MaxValue);
        Pump();
        Check((int)Get(model, "LitSegments")! == (int)Math.Floor(0.75 * int.MaxValue) && VisualTreeHelper.GetDrawing(bar).Children.Count < 2000, "maximum segment count renders without allocating each segment");
        window.Content = details;
        Pump();
        var editor = (TextBox)((PropertyValueSelector)details.FindName("SegmentSelector")).FindName("LiteralEditor");
        editor.Text = "0";
        editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Check(((string)Get(Get(model, "SegmentSource")!, "Status")!).Length > 0 && (int)Get(model, "SegmentCount")! == int.MaxValue, "invalid segment count is reported without changing configuration");
        editor.Text = "8";
        editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Check(((string)Get(Get(model, "SegmentSource")!, "Status")!).Length == 0 && (int)Get(model, "SegmentCount")! == 8 && (int)Get(model, "LitSegments")! == 6, "settings editor changes segment count");
        var selector = Descendants(details).OfType<ComboBox>().Single(item => item.Name == "PropertySelector");
        selector.Text = "right";
        selector.GetBindingExpression(ComboBox.TextProperty)!.UpdateSource();
        Check((string)Get(model, "PropertyName")! == "right" && (int)Get(model, "LitSegments")! == 2, "settings selector switches numeric property");
        var minimumEditor = (TextBox)((PropertyValueSelector)details.FindName("MinimumSelector")).FindName("LiteralEditor");
        var maximumEditor = (TextBox)((PropertyValueSelector)details.FindName("MaximumSelector")).FindName("LiteralEditor");
        minimumEditor.Text = "-50";
        minimumEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        maximumEditor.Text = "50";
        maximumEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Check((double)Get(model, "Minimum")! == -50 && (double)Get(model, "Maximum")! == 50 && (int)Get(model, "LitSegments")! == 6, "configured range updates thresholds");
        vars.Set("right", 50d);
        Check((int)Get(model, "LitSegments")! == 8, "configured maximum lights all segments");
        vars.Set("right", "not numeric");
        Check((int)Get(model, "LitSegments")! == 0 && ((string)Get(model, "Status")!).Contains("unavailable"), "wrong property type is reported");
        vars.Set("right", 50d);
        var addChannel = (System.Windows.Input.ICommand)Get(model, "AddChannelCommand")!;
        addChannel.Execute(null); addChannel.Execute(null);
        Check((int)Get(model, "ColumnCount")! == 3, "add button adds channels");
        Set(model, "SelectedColumn", 2);
        Set(model, "PropertyName", "right");
        Set(model, "SelectedColumn", 3);
        Set(model, "PropertyName", "right");
        Set(model, "SelectedColumn", 1);
        var baseSelector = (PropertyValueSelector)details.FindName("ForegroundColorSelector");
        var basePicker = (SingleColorPicker)baseSelector.FindName("ColorEditor");
        basePicker.SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Blue);
        Check((Color)Get(model, "BaseColor")! == Colors.Blue, "base picker updates color");
        var stops = (IList)Get(model, "ColorStops")!;
        ((ICommand)Get(model, "AddColorStopCommand")!).Execute(null);
        var stop = stops[0]!;
        Pump();
        var heightSelector = Descendants(details).OfType<PropertyValueSelector>().Single(item => item.Kind == PropertyValueKind.Number && ReferenceEquals(item.DataContext, stop));
        var heightEditor = (TextBox)heightSelector.FindName("LiteralEditor");
        heightEditor.Text = "101";
        heightEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Check(((string)Get(stop, "HeightStatus")!).Length > 0 && (double)Get(stop, "Height")! == 100d, "invalid stop height is reported");
        heightEditor.Text = "50";
        heightEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Check(((string)Get(stop, "HeightStatus")!).Length == 0 && (double)Get(stop, "Height")! == 50d, "stop height editor updates position");
        var stopSelector = Descendants(details).OfType<PropertyValueSelector>().Single(item => item.Kind == PropertyValueKind.Color && ReferenceEquals(item.DataContext, stop));
        var stopPicker = (SingleColorPicker)stopSelector.FindName("ColorEditor");
        stopPicker.SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Lime);
        Check((Color)Get(stop, "Color")! == Colors.Lime, "stop picker updates color");
        stopPicker.SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Red);
        Check((Color)Get(stop, "Color")! == Colors.Red, "stop picker restores red");

        window.Content = view;
        Pump();
        rectangles = VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().ToArray();
        Check(rectangles.Length == 24, "three columns with eight segments each");
        Check(Enumerable.Range(0, 3).All(column => rectangles.Skip(column * 8).Take(3).All(item => item.Brush is SolidColorBrush brush && brush.Color == Colors.Blue) && rectangles.Skip(column * 8 + 3).Take(5).All(item => item.Brush is SolidColorBrush brush && brush.Color == Colors.Red)), "stepped colors apply at threshold in every column");
        Set(model, "UseGradient", true);
        Pump();
        rectangles = VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().ToArray();
        var firstColor = ((SolidColorBrush)rectangles[0].Brush).Color;
        Check(firstColor == Color.FromRgb(64, 0, 191) && Enumerable.Range(0, 3).All(column => ((SolidColorBrush)rectangles[column * 8].Brush).Color == firstColor), "gradient interpolates consistently across columns");
        ((ICommand)Get(model, "AddColorStopCommand")!).Execute(null);
        var secondStop = stops[1]!;
        Set(secondStop, "Height", 75d);
        Set(secondStop, "Color", Colors.Yellow);
        Pump();
        rectangles = VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().ToArray();
        Check(((SolidColorBrush)rectangles[5].Brush).Color == Colors.Yellow, "additional color stop reaches exact height");
        ((ICommand)Get(model, "RemoveColorStopCommand")!).Execute(secondStop);
        var unitType = Get(model, "HeightUnit")!.GetType();
        Set(model, "HeightUnit", Enum.Parse(unitType, "Segment"));
        Check((double)Get(stop, "Height")! == 4d, "percent to segment preserves height");
        Set(model, "HeightUnit", Enum.Parse(unitType, "PropertyValue"));
        Check((double)Get(stop, "Height")! == 0d, "segment to property value preserves height");
        Set(model, "HeightUnit", Enum.Parse(unitType, "Percentage"));
        Check((double)Get(stop, "Height")! == 50d, "property value to percent preserves height");
        var colorSaved = ((ITreeItemDocumentData)model).SaveDocumentData();
        var colorCopy = model.Copy();
        Check(((ITreeItemDocumentData)colorCopy).SaveDocumentData().GetRawText() == colorSaved.GetRawText(), "columns and colors survive save and copy");
        ((ICommand)Get(model, "RemoveColorStopCommand")!).Execute(stop);
        Check(stops.Count == 0, "remove color stop");
        ((ITreeItemDocumentData)model).LoadDocumentData(colorSaved);
        Check((int)Get(model, "ColumnCount")! == 3 && stops.Count == 1 && (bool)Get(model, "UseGradient")!, "columns and colors restore");
        Set(model, "ColumnCount", 15);
        Pump();
        Check(VisualTreeHelper.GetDrawing(bar).Children.Count == 120, "maximum column count renders all configured bars");
        using var oldSettings = JsonDocument.Parse("{\"PropertyName\":\"right\",\"SegmentCount\":8,\"Minimum\":0,\"Maximum\":100,\"ColumnCount\":3}");
        ((ITreeItemDocumentData)model).LoadDocumentData(oldSettings.RootElement);
        Check((int)Get(model, "ColumnCount")! == 3 && (Color)Get(model, "BaseColor")! == Colors.LimeGreen && stops.Count == 0, "legacy settings retain defaults");
        Set(model, "SelectedColumn", 2);
        Check((string)Get(model, "PropertyName")! == "right", "legacy property migrates to every existing column");
        vars.Set("left", 25d);
        vars.Set("right", 50d);
        vars.Set("third", 75d);
        Set(model, "FadeMilliseconds", 0d);
        Set(model, "SelectedColumn", 1);
        Set(model, "PropertyName", "left");
        Set(model, "SelectedColumn", 3);
        Set(model, "PropertyName", "third");
        Set(model, "ColumnCount", 2);
        Set(model, "ColumnCount", 3);
        Set(model, "SelectedColumn", 3);
        Check((string)Get(model, "PropertyName")! == "third", "hidden column assignment retained");
        Pump();
        rectangles = VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().ToArray();
        Check(Enumerable.Range(0, 3).All(column => rectangles.Skip(column * 8).Take(8).Count(item => item.Brush is SolidColorBrush brush && brush.Color == Colors.LimeGreen) == (column + 1) * 2), "columns independently display their own properties");
        Set(model, "VisibleRows", 3);
        Pump();
        rectangles = VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().ToArray();
        Check(Enumerable.Range(0, 3).All(column => rectangles.Skip(column * 8).Take(8).Select((item, row) => (item, row)).Where(pair => pair.item.Brush is SolidColorBrush brush && brush.Color == Colors.LimeGreen).Select(pair => pair.row).SequenceEqual(Enumerable.Range(column * 2, 3))), "centered band follows each column level");
        Set(model, "VisibleRows", 4);
        vars.Set("left", 100d);
        Pump();
        rectangles = VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().ToArray();
        Check(rectangles.Take(8).Select((item, row) => (item, row)).Where(pair => pair.item.Brush is SolidColorBrush brush && brush.Color == Colors.LimeGreen).Select(pair => pair.row).SequenceEqual(Enumerable.Range(4, 4)), "even band stays inside top boundary");
        var savedColumns = ((ITreeItemDocumentData)model).SaveDocumentData();
        var columnsCopy = model.Copy();
        Check(((ITreeItemDocumentData)columnsCopy).SaveDocumentData().GetRawText() == savedColumns.GetRawText(), "independent assignments and row count persist");
        Set(model, "VisibleRows", 0);
        vars.Set("left", 0d);
        Pump();
        Set(model, "FadeMilliseconds", 400d);
        vars.Set("left", 100d);
        PumpFor(120);
        var fadeIn = ((SolidColorBrush)VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().First().Brush).Color;
        Check(fadeIn != Colors.DarkGreen && fadeIn != Colors.LimeGreen, $"rows fade in over time (color {fadeIn})");
        PumpFor(450);
        Check(((SolidColorBrush)VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().First().Brush).Color == Colors.LimeGreen, "fade in reaches full brightness");
        vars.Set("left", 0d);
        PumpFor(120);
        var fadeOut = ((SolidColorBrush)VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().First().Brush).Color;
        Check(fadeOut != Colors.DarkGreen && fadeOut != Colors.LimeGreen, "rows fade out over time");
        PumpFor(450);
        Check(((SolidColorBrush)VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().First().Brush).Color == Colors.DarkGreen, "fade out reaches off color");
        var savedFade = ((ITreeItemDocumentData)model).SaveDocumentData();
        Check((double)Get(model.Copy(), "FadeMilliseconds")! == 400d, "fade duration persists in copies");
        life.OnDocumentItemDetached();
        vars.Set("left", 100d);
        bar.InvalidateVisual();
        Pump();
        Check(((SolidColorBrush)VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().First().Brush).Color == Colors.DarkGreen, "detached display does not read new values");
        life.OnDocumentItemReattached();
        PumpFor(450);
        Check(((SolidColorBrush)VisualTreeHelper.GetDrawing(bar).Children.OfType<GeometryDrawing>().First().Brush).Color == Colors.LimeGreen, "reattached display refreshes independent column");
        ((ITreeItemDocumentData)model).LoadDocumentData(savedFade);
        Check((double)Get(model, "FadeMilliseconds")! == 400d, "fade duration restores from document");
        life.OnDocumentItemDetached();
        window.Close();
    }
    [STAThread]
    static void Main(string[] args)
    {
        _ = new Application();
        var vars = new VariableHandler();
        vars.Set("left", -25);
        vars.Set("right", 35d);
        vars.Set("shade", System.Drawing.Color.Blue);
        if (args.Length == 1 && args[0] == "base-control")
        {
            BaseControlChecks.Run();
            Console.WriteLine("Base control verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "base-control-details")
        {
            BaseControlDetailsChecks.Run();
            Console.WriteLine("Base control details verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "base-control-test-window")
        {
            BaseControlTestWindowChecks.Run();
            Console.WriteLine("Base control test window verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "base-control-bindings")
        {
            BaseControlBindingChecks.Run();
            Console.WriteLine("Base control property binding verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "base-control-tree")
        {
            BaseControlTreeChecks.Run();
            Console.WriteLine("Base control tree verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "property-manager-font")
        {
            VariabeleManagerFontChecks.Run();
            Console.WriteLine("Variable Manager font editor verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "property-manager-placement")
        {
            VariabeleManagerPlacementChecks.Run();
            Console.WriteLine("Variable Manager placement editor verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "variable-grouping")
        {
            VariableGroupingChecks.Run();
            VariableComboGroupingChecks.Run();
            FunctionGeneratorDestinationsChecks.Run();
            FunctionGeneratorIndependentOutputsChecks.Run();
            FunctionGeneratorDirectRunningChecks.Run();
            Console.WriteLine("Variable grouping and function generator destination verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "brush-variables")
        {
            BrushVariableChecks.Run();
            Console.WriteLine("Brush variable verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "color-picker-control")
        {
            ColorPickerControlChecks.Run();
            Console.WriteLine("Color picker control verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "calculator-view")
        {
            CalculatorViewChecks.Run();
            CalculatorHostChecks.Run();
            Console.WriteLine("Calculator view verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "calculator-gradients")
        {
            CalculatorGradientChecks.Run();
            Console.WriteLine("Calculator gradient verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "matrix-variables")
        {
            MatrixVariableChecks.Run();
            Console.WriteLine("Matrix variable verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "vectors")
        {
            VectorChecks.Run();
            Console.WriteLine("Vector struct and calculator verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "matrix-calculator")
        {
            MatrixCalculatorChecks.Run();
            Console.WriteLine("Matrix calculator verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "plane-controls")
        {
            PlaneControlsChecks.Run();
            Console.WriteLine("Plane controls verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "point-viewers")
        {
            PointDataPortableChecks.Run();
            PointViewersChecks.Run();
            Console.WriteLine("Point viewer verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "base-control-brushes")
        {
            BaseControlBrushChecks.Run();
            Console.WriteLine("Base control brush verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "choice-control-brushes")
        {
            ChoiceControlBrushChecks.Run();
            Console.WriteLine("Choice control brush verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "state-text-colors")
        {
            StateTextColorChecks.Run();
            Console.WriteLine("State text color verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "display-control-brushes")
        {
            DisplayControlBrushChecks.Run();
            JoystickDetailsPreviewChecks.Run();
            Console.WriteLine("Display control brush verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "document-size")
        {
            DocumentSizeChecks.Run();
            DocumentSizeViewChecks.Run();
            WindowPlacementChecks.Run();
            DetailsExpanderStateChecks.Run();
            Console.WriteLine("Document size, window placement, and details expander verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "grid-control")
        {
            GridControlChecks.Run();
            GridCellFitChecks.Run();
            DocumentGridFitChecks.Run();
            ResponsiveFitStatusChecks.Run();
            GridCellDropChecks.Run();
            GridCellBorderChecks.Run();
            GridCellDetailsChecks.Run();
            CellGridGripperChecks.Run();
            Console.WriteLine("Grid control verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "grid-appearance")
        {
            GridAppearanceChecks.Run();
            Console.WriteLine("Grid appearance verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "grid-caption-appearance")
        {
            GridCaptionAppearanceChecks.Run();
            Console.WriteLine("Grid caption appearance verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "meter-caption-placement")
        {
            MeterCaptionPlacementChecks.Run();
            Console.WriteLine("Meter caption placement verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "property-value-selector")
        {
            PropertyValueSelectorChecks.Run();
            Console.WriteLine("Property value selector verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "joystick-return")
        {
            JoystickReturnChecks.Run();
            Console.WriteLine("Joystick return verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "numeric-return")
        {
            NumericInputRulesChecks.Run();
            NumericInputAdapterChecks.Run();
            NumericReturnChecks.Run();
            Console.WriteLine("Numeric return verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "buttons-portable")
        {
            ButtonsPortableChecks.Run();
            Console.WriteLine("Portable Buttons verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "flight-portable")
        {
            FlightInstrumentPortableChecks.Run();
            Console.WriteLine("Portable flight instrument verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "variables-portable")
        {
            DocumentVariablesPortableChecks.Run();
            Console.WriteLine("Portable document variable verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "cell-grid-portable")
        {
            CellGridPortableChecks.Run();
            Console.WriteLine("Portable cell grid verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "manual-communication-portable")
        {
            ManualCommunicationPortableChecks.Run();
            MqttRuntimeChecks.Run();
            Console.WriteLine("Portable manual communication verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "point-viewer-portable")
        {
            PointViewerPortableChecks.Run();
            Console.WriteLine("Portable point viewer verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "vu-meter-portable")
        {
            VuMeterPortableChecks.Run();
            Console.WriteLine("Portable VU meter verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "potmeter-base")
        {
            PotMeterChecks.Run();
            Console.WriteLine("PotMeter verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "potmeter-registration")
        {
            PotMeterRegistrationChecks.Run();
            Console.WriteLine("PotMeter registration verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "scope-registration")
        {
            ScopeRegistrationChecks.Run();
            Console.WriteLine("Scope registration verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "xy-scope")
        {
            XYScopeChecks.Run();
            XYScopeStrokeWidthChecks.Run();
            Console.WriteLine("XY scope verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "xy-scope-stroke-width")
        {
            XYScopeStrokeWidthChecks.Run();
            Console.WriteLine("XY scope stroke width verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "led-bar-control")
        {
            LedBarControlChecks.Run();
            Console.WriteLine("LED bar verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "vu-meter-control")
        {
            VuMeterControlChecks.Run();
            Console.WriteLine("VU meter verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "analog-vu-meter-control")
        {
            AnalogVuMeterControlChecks.Run();
            Console.WriteLine("Analog VU meter verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "base-control-spacing")
        {
            BaseControlSpacingChecks.Run();
            Console.WriteLine("Base control spacing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "main-document-selection")
        {
            MainDocumentSelectionChecks.Run();
            Console.WriteLine("Main document selection verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "buttons-control")
        {
            ButtonsControlChecks.Run();
            Console.WriteLine("Buttons control verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "leds-control")
        {
            LedsControlChecks.Run();
            Console.WriteLine("LEDs control verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "struct-bindings")
        {
            StructBindingChecks.Run();
            Console.WriteLine("Struct binding verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "complex-messages")
        {
            ComplexMessageChecks.Run();
            Console.WriteLine("Complex message verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "property-usages")
        {
            PropertyUsageChecks.Run();
            Console.WriteLine("Property usage verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "communication")
        {
            PortableCommunicationChecks.Run();
            CommunicationLogAdapterChecks.Run();
            CommunicationChecks.Run();
            Console.WriteLine("Communication verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "led-bar")
        {
            CheckLedBar(vars);
            Console.WriteLine("LED bar verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "grid-container")
        {
            ContainerChecks.CheckGrid();
            Console.WriteLine("Grid container verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "grid-drag")
        {
            GridDragChecks.Run();
            Console.WriteLine("Grid drag verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "vu-details")
        {
            VUMeterDetailsChecks.Run();
            Console.WriteLine("VU meter details verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "vu-sizing")
        {
            VUMeterBaseChecks.Run();
            Console.WriteLine("VU meter sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "ledbar-sizing")
        {
            LedBarSizingChecks.Run();
            Console.WriteLine("LED bar sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "ledbar-captions")
        {
            LedBarCaptionChecks.Run();
            Console.WriteLine("LED bar caption verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "ledbar-columns")
        {
            LedBarColumnChecks.Run();
            Console.WriteLine("LED bar column verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "ledbar-appearance")
        {
            LedBarAppearanceChecks.Run();
            Console.WriteLine("LED bar appearance verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "ledbar-selectors")
        {
            LedBarSelectorChecks.Run();
            Console.WriteLine("LED bar selector verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "slider-sizing")
        {
            SliderSizingChecks.Run();
            Console.WriteLine("Slider sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "joystick-sizing")
        {
            JoystickSizingChecks.Run();
            Console.WriteLine("Joystick sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "potentiometer-sizing")
        {
            PotentiometerSizingChecks.Run();
            Console.WriteLine("Potentiometer sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "checkbox-sizing")
        {
            CheckBoxSizingChecks.Run();
            Console.WriteLine("Check box sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "combobox-sizing")
        {
            ComboBoxSizingChecks.Run();
            Console.WriteLine("Combo box sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "radiobuttonset-sizing")
        {
            RadioButtonSetSizingChecks.Run();
            Console.WriteLine("Radio button set sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "onoff-sizing")
        {
            OnOffButtonSizingChecks.Run();
            Console.WriteLine("On-off button sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "input-details")
        {
            InputDetailsChecks.Run();
            Console.WriteLine("Input details verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "input-captions")
        {
            InputCaptionChecks.Run();
            Console.WriteLine("Input caption verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "caption-colors")
        {
            CaptionColorChecks.Run();
            Console.WriteLine("Caption color verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "scope-sizing")
        {
            ScopeBaseChecks.Run();
            Console.WriteLine("Oscilloscope sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "xy-sizing")
        {
            XYBaseChecks.Run();
            Console.WriteLine("XY control sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "plot-details")
        {
            PlotDetailsChecks.Run();
            Console.WriteLine("Plot details verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "scope-names")
        {
            PlotDetailsChecks.Run(scopeNamesOnly: true);
            Console.WriteLine("Oscilloscope legend and channel name verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "scope-selectors")
        {
            OscilloscopeSelectorChecks.Run();
            Console.WriteLine("Oscilloscope selector verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "scope-appearance")
        {
            ScopeAppearanceChecks.Run();
            Console.WriteLine("Oscilloscope appearance verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "scope-scale")
        {
            OscilloscopeScaleChecks.Run();
            Console.WriteLine("Oscilloscope scale verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "right-panel")
        {
            RightPanelChecks.Run();
            Console.WriteLine("Right panel sizing verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "border-width")
        {
            BorderWidthChecks.Run();
            Console.WriteLine("Border width verification passed.");
            return;
        }
        if (args.Length == 1 && args[0] == "potentiometer-colors")
        {
            var colorWindow = new Window { Width = 900, Height = 800, ShowInTaskbar = false };
            colorWindow.Show();
            CheckPotentiometerColors(colorWindow, vars);
            colorWindow.Close();
            Console.WriteLine("Potentiometer color verification passed.");
            return;
        }
        var vu = New("VUMeterViewModel", vars);
        var life = (IDocumentItemDetached)vu;
        life.OnDocumentItemReattached();
        var inputs = (IList)Get(vu, "Inputs-old")!;
        var first = inputs[0]!;
        Set(first, "PropertyName", "left");
        ((ICommand)Get(vu, "AddInputCommand")!).Execute(null);
        var second = inputs[1]!;
        Set(second, "PropertyName", "right");
        Set(second, "Color", "Red");
        Check((double)Get(first, "Angle")! == -25 && (double)Get(second, "Angle")! == 35, "multiple angles");
        vars.Set("right", 80);
        Check((double)Get(second, "Angle")! == 50 && (bool)Get(second, "IsPeakActive")!, "clamp and peak");
        var view = new VUMeterView { DataContext = vu };
        var window = new Window { Content = view, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        Pump();
        var lines = Descendants(view).OfType<System.Windows.Shapes.Line>().Where(l => l.Stroke is SolidColorBrush b && (b.Color == Colors.Red || b.Color == Colors.Black)).ToList();
        Check(lines.Any(l => l.RenderTransform is RotateTransform r && r.Angle == -25) && lines.Any(l => l.RenderTransform is RotateTransform r && r.Angle == 50), "render both needles");
        int dirty = 0;
        ((IDocumentDataChangeNotifier)vu).DocumentDataChanged += (_, _) => dirty++;
        Set(vu, "ShowLegend", true);
        Pump();
        Check(dirty == 1 && Descendants(view).OfType<TextBlock>().Any(t => t.IsVisible && t.Text == "right"), "visible VU legend and dirty state");
        Set(vu, "ShowLegend", false);
        Pump();
        Check(!Descendants(view).OfType<TextBlock>().Any(t => t.IsVisible && t.Text == "right"), "hidden VU legend");
        Set(vu, "ShowLegend", true);
        var saved = ((ITreeItemDocumentData)vu).SaveDocumentData();
        var copy = ((TreeItemNode)vu).Copy();
        Check(((ITreeItemDocumentData)copy).SaveDocumentData().GetRawText() == saved.GetRawText(), "VU save and copy");
        using var legacy = JsonDocument.Parse("{\"PropertyName\":\"left\"}");
        var legacyRejected = false;
        try { ((ITreeItemDocumentData)copy).LoadDocumentData(legacy.RootElement); }
        catch (System.IO.InvalidDataException) { legacyRejected = true; }
        Check(legacyRejected, "legacy VU documents are rejected");
        vars.Remove("right");
        Check(!(bool)Get(second, "IsAvailable")! && (string)Get(second, "PropertyName")! == "right", "missing binding retained");
        vars.Set("right", 10);
        Check((bool)Get(second, "IsAvailable")! && (double)Get(second, "Angle")! == 10, "binding restored");
        life.OnDocumentItemDetached();
        vars.Set("right", 22);
        Check((double)Get(second, "Angle")! == 10, "detach stops updates");
        life.OnDocumentItemReattached();
        Check((double)Get(second, "Angle")! == 22, "reattach refreshes");
        var editsBefore = dirty;
        Task.Run(() => vars.Set("right", 33)).GetAwaiter().GetResult();
        Pump();
        Check((double)Get(second, "Angle")! == 33 && dirty == editsBefore, "worker update not a document edit");
        ((ICommand)Get(vu, "RemoveInputCommand")!).Execute(second);
        Check(inputs.Count == 1, "remove input");
        var xy = New("XYControlViewModel", vars);
        ((IDocumentItemDetached)xy).OnDocumentItemReattached();
        var point = ((IList)Get(xy, "Points")!)[0]!;
        Set(point, "XProperty", "left");
        Set(point, "YProperty", "right");
        Set(point, "ColorProperty", "shade");
        var xyView = new XYControlView { DataContext = xy };
        window.Content = xyView;
        Set(xy, "ShowLegend", true);
        Pump();
        Check(Descendants(xyView).OfType<Border>().Any(b => b.Background is SolidColorBrush brush && brush.Color == Colors.Blue && b.Width == 12), "XY legend bound color");
        vars.Set("shade", System.Drawing.Color.Green);
        Pump();
        Check(Descendants(xyView).OfType<Border>().Any(b => b.Background is SolidColorBrush brush && brush.Color == Colors.Green && b.Width == 12), "XY legend live color");
        var xySaved = ((ITreeItemDocumentData)xy).SaveDocumentData();
        var xyCopy = ((TreeItemNode)xy).Copy();
        Check(((ITreeItemDocumentData)xyCopy).SaveDocumentData().GetRawText() == xySaved.GetRawText(), "XY legend save copy");
        var scope = New("OscilloscopeViewModel", vars);
        var channel = ((IList)Get(scope, "Channels")!)[0]!;
        Set(channel, "InputProperty", "left");
        Set(channel, "ColorProperty", "shade");
        var sample = scope.GetType().GetMethod("Sample", BindingFlags.NonPublic | BindingFlags.Instance)!;
        sample.Invoke(scope, [100d]);
        Set(scope, "ShowLegend", true);
        var scopeView = new OscilloscopeView { DataContext = scope };
        window.Content = scopeView;
        Pump();
        Check(Descendants(scopeView).OfType<Border>().Any(b => b.Background is SolidColorBrush brush && brush.Color == Colors.Green && b.Width == 12), "scope legend color");
        vars.Set("shade", System.Drawing.Color.Blue);
        sample.Invoke(scope, [100.02]);
        Pump();
        Check(Descendants(scopeView).OfType<Border>().Any(b => b.Background is SolidColorBrush brush && brush.Color == Colors.Blue && b.Width == 12), "scope legend live color");
        var scopeSaved = ((ITreeItemDocumentData)scope).SaveDocumentData();
        var scopeCopy = ((TreeItemNode)scope).Copy();
        Check(((ITreeItemDocumentData)scopeCopy).SaveDocumentData().GetRawText() == scopeSaved.GetRawText(), "scope legend save copy");
        using var scopeLegacy = JsonDocument.Parse(scopeSaved.GetRawText().Replace(",\"ShowLegend\":true", ""));
        ((ITreeItemDocumentData)scopeCopy).LoadDocumentData(scopeLegacy.RootElement);
        Check(!(bool)Get(scopeCopy, "ShowLegend")!, "old scope legend default");
        ((IDocumentItemDetached)xy).OnDocumentItemDetached();
        life.OnDocumentItemDetached();
        CheckPotentiometerColors(window, vars);
        window.Close();
        Console.WriteLine("Legend, multi-input VU, and potentiometer color verification passed.");
    }
}
