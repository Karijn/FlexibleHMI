using System.Collections;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using FunctionGenerator.UI;
using Inputs.UI;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class StructBindingChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static object? Get(object item, string name) => item.GetType().GetProperty(name)!.GetValue(item);
    private static void Set(object item, string name, object value) => item.GetType().GetProperty(name)!.SetValue(item, value);
    private static TreeItemNode New(Type assemblyType, string type, VariableHandler variables) =>
        (TreeItemNode)Activator.CreateInstance(assemblyType.Assembly.GetType(type, true)!, variables)!;
    private static void Pump(int milliseconds = 0)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(1, milliseconds)) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        registry.SaveDefinition(new StructTypeDefinition("Nested", [new("inner", "Double")]));
        registry.SaveDefinition(new StructTypeDefinition("Vector", [new("x", "Double"), new("y", "Double"), new("count", "Integer"), new("enabled", "Boolean"), new("choice", "String"), new("nested", "Nested")]));
        variables.Set("Device", registry.ParseValue("Vector", "{\"x\":1.0,\"y\":2.0,\"count\":3,\"enabled\":false,\"choice\":\"Option 1\",\"nested\":{\"inner\":4.0}}"));
        Check(PropertyBinding.GetNames<double>(variables).Contains("Device.nested.inner"), "nested numeric field offered");
        Check(PropertyBinding.TryGet<double>(variables, "Device.x", out var x) && x == 1, "field read");
        Check(PropertyBinding.TrySet(variables, "Device.x", 5d) && PropertyBinding.TryGet<double>(variables, "Device.y", out var y) && y == 2, "field write preserves siblings");
        variables.Set("Device.x", 99);
        Check(PropertyBinding.TryGet<int>(variables, "Device.x", out var direct) && direct == 99 && !PropertyBinding.GetNames<double>(variables).Contains("Device.x"), "top-level name takes precedence over colliding field");
        variables.Remove("Device.x");
        var nested = new StructValue("Nested", new Dictionary<string, object?> { ["c"] = 1d });
        var shorter = new StructValue("Short", new Dictionary<string, object?> { ["b.c"] = 2d });
        variables.Set("Collision", new StructValue("Root", new Dictionary<string, object?> { ["a.b"] = nested, ["a"] = shorter }));
        Check(!PropertyBinding.TrySet(variables, "Collision.a.b.c", 4) && PropertyBinding.TryGet<double>(variables, "Collision.a.b.c", out var collision) && collision == 1d, "writes respect longest field-path precedence");
        variables.Set("Collision.a", new StructValue("Shadow", new Dictionary<string, object?> { ["b.c"] = true }));
        Check(!PropertyBinding.GetNames<double>(variables).Contains("Collision.a.b.c") && PropertyBinding.GetNames<bool>(variables).Contains("Collision.a.b.c"), "selectors respect shadowing by longer root names");
        variables.Remove("Collision.a");
        variables.Remove("Collision");
        var changes = 0;
        variables.VariableChanged += (_, change) => { if (change.Name == "Device") Interlocked.Increment(ref changes); };
        Parallel.Invoke(
            () => { for (var i = 0; i < 100; i++) Check(variables.TrySetStructField("Device", "x", (double)i), "concurrent X write"); },
            () => { for (var i = 0; i < 100; i++) Check(variables.TrySetStructField("Device", "y", (double)i), "concurrent Y write"); });
        Check(changes == 200 && PropertyBinding.TryGet<double>(variables, "Device.x", out x) && x == 99 && PropertyBinding.TryGet<double>(variables, "Device.y", out y) && y == 99, "atomic writes preserve siblings and publish root changes");
        PropertyBinding.TrySet(variables, "Device.y", 2d);

        var slider = New(typeof(InputDetails), "Inputs.UI.Slider.SliderViewModel", variables);
        ((IDocumentItemDetached)slider).OnDocumentItemReattached();
        Check(((IEnumerable)Get(slider, "PropertyNames")!).Cast<string>().Contains("Device.x"), "numeric input offers struct field");
        Set(slider, "PropertyName", "Device.x");
        Set(slider, "NumericValue", 12d);
        Check(PropertyBinding.TryGet<double>(variables, "Device.x", out x) && x == 12 && !variables.GetVariableNames().Contains("Device.x"), "input writes field, not a separate property");
        Check(PropertyBinding.TrySet(variables, "Device.x", 13d), "external field update");
        Check((double)Get(slider, "NumericValue")! == 13d, "input follows root changes");
        var saved = ((ITreeItemDocumentData)slider).SaveDocumentData();
        Check(((ITreeItemDocumentData)slider.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "input field binding survives copy");
        var joystick = New(typeof(InputDetails), "Inputs.UI.JoyStick.JoystickViewModel", variables);
        ((IDocumentItemDetached)joystick).OnDocumentItemReattached();
        Set(joystick, "PropertyName", "Device.x");
        Set(joystick, "YPropertyName", "Device.y");
        Set(joystick, "NumericValue", -0.5d);
        Set(joystick, "YValue", 0.5d);
        Check(PropertyBinding.TryGet<double>(variables, "Device.x", out x) && x == -0.5 && PropertyBinding.TryGet<double>(variables, "Device.y", out y) && y == 0.5, "joystick writes both fields");
        ((IDocumentItemDetached)joystick).OnDocumentItemDetached();
        PropertyBinding.TrySet(variables, "Device.x", 13d);
        PropertyBinding.TrySet(variables, "Device.y", 2d);

        var boolean = New(typeof(InputDetails), "Inputs.UI.CheckBoxViewModel", variables);
        ((IDocumentItemDetached)boolean).OnDocumentItemReattached();
        Set(boolean, "PropertyName", "Device.enabled");
        Set(boolean, "BooleanValue", true);
        Check(PropertyBinding.TryGet<bool>(variables, "Device.enabled", out var enabled) && enabled, "Boolean input writes struct field");
        var choice = New(typeof(InputDetails), "Inputs.UI.ComboBoxViewModel", variables);
        ((IDocumentItemDetached)choice).OnDocumentItemReattached();
        Set(choice, "PropertyName", "Device.choice");
        Set(choice, "SelectedOption", "Option 2");
        Check(PropertyBinding.TryGet<string>(variables, "Device.choice", out var option) && option == "Option 2", "choice input writes struct field");

        var meter = New(typeof(VUMeterView), "VUMeter.UI.VUMeterViewModel", variables);
        ((IDocumentItemDetached)meter).OnDocumentItemReattached();
        var input = ((IList)Get(meter, "Inputs")!)[0]!;
        Set(input, "PropertyName", "Device.x");
        Check((double)Get(input, "Angle")! == 13, "meter reads field");
        PropertyBinding.TrySet(variables, "Device.x", 20d);
        Check((double)Get(input, "Angle")! == 20, "meter follows parent updates");
        Set(meter, "ShowLegendProperty", "Device.enabled");
        Check((bool)Get(meter, "EffectiveShowLegend")!, "Boolean field controls legend");
        var led = New(typeof(XYPlot), "VUMeter.UI.LedBarViewModel", variables);
        ((IDocumentItemDetached)led).OnDocumentItemReattached();
        Set(led, "PropertyName", "Device.x");
        Check((int)Get(led, "LitSegments")! == 2, "LED bar reads struct field");
        PropertyBinding.TrySet(variables, "Device.x", 30d);
        Check((int)Get(led, "LitSegments")! == 3, "LED bar follows struct updates");
        PropertyBinding.TrySet(variables, "Device.x", 20d);

        var xy = New(typeof(XYPlot), "VUMeter.UI.XYControlViewModel", variables);
        ((IDocumentItemDetached)xy).OnDocumentItemReattached();
        var point = ((IList)Get(xy, "Points")!)[0]!;
        Set(point, "XProperty", "Device.x");
        Set(point, "YProperty", "Device.y");
        PropertyBinding.TrySet(variables, "Device.y", 7d);
        Check((Point?)Get(point, "Position") == new Point(20, 7), "XY output updates from struct fields");
        Set(point, "ShowTrail", true);
        Task.Run(() => { PropertyBinding.TrySet(variables, "Device.x", 21d); PropertyBinding.TrySet(variables, "Device.x", 22d); }).GetAwaiter().GetResult();
        Pump();
        var trail = ((IEnumerable)Get(point, "Trail")!).Cast<Point>().ToArray();
        Check(trail.Contains(new Point(21, 7)) && trail.Contains(new Point(22, 7)), "XY trail retains queued field snapshots");
        PropertyBinding.TrySet(variables, "Device.x", 20d);
        var scope = New(typeof(XYPlot), "VUMeter.UI.OscilloscopeViewModel", variables);
        ((IDocumentItemDetached)scope).OnDocumentItemReattached();
        var channel = ((IList)Get(scope, "Channels")!)[0]!;
        Set(channel, "InputProperty", "Device.x");
        scope.GetType().GetMethod("Sample", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(scope, [100d]);
        Check(((IList)Get(channel, "Samples")!).Count > 0, "oscilloscope samples a struct field");

        var generator = new FunctionGeneratorViewModel(variables);
        ((IDocumentItemDetached)generator).OnDocumentItemReattached();
        Check(generator.AvailableProperties.Contains("Device.x") && generator.BooleanProperties.Contains("Device.enabled"), "generator selectors include fields");
        var output = generator.Outputs[0];
        output.PropertyName = "Device.count";
        output.Amplitude = 0;
        output.Offset = 4.7;
        output.UpdateIntervalMilliseconds = 10;
        output.StartGeneration();
        Pump(80);
        output.StopGeneration();
        Check(PropertyBinding.TryGet<int>(variables, "Device.count", out var count) && count == 5, "generator rounds samples into integer field");
        Check(PropertyBinding.TryGet<double>(variables, "Device.x", out x) && x == 20, "generator preserves sibling fields");
        output.PropertyName = "Device.y";
        output.OffsetPropertyName = "Device.x";
        output.StartGeneration();
        Pump(80);
        output.StopGeneration();
        Check(PropertyBinding.TryGet<double>(variables, "Device.y", out y) && y == 20, "generator reads and writes Double fields");
        output.OffsetPropertyName = "";
        output.PropertyName = "Device.count";
        PropertyBinding.TrySet(variables, "Device.enabled", false);
        generator.StartStopPropertyName = "Device.enabled";
        output.StartGeneration();
        Pump(80);
        Check(output.IsRunning, "unchanged Boolean sibling does not stop a manually started generator");
        output.StopGeneration();
        PropertyBinding.TrySet(variables, "Device.enabled", true);
        Pump(80);
        Check(output.IsRunning, "Boolean struct field starts generator");
        PropertyBinding.TrySet(variables, "Device.enabled", false);
        Pump(20);
        Check(!output.IsRunning, "Boolean struct field stops generator");
        generator.StartStopPropertyName = "";
        output.Offset = (double)int.MaxValue + 1;
        output.StartGeneration();
        Pump(80);
        Check(!output.IsRunning && output.Status.Contains("Integer range"), "generator reports out-of-range Integer samples");
        output.Offset = 1;
        output.StartGeneration();
        variables.Remove("Device");
        Pump(80);
        Check(!output.IsRunning && output.Status.Contains("missing") && !variables.GetVariableNames().Contains("Device.count"), "removed field stops generator without creating a dotted property");
        ((IDocumentItemDetached)generator).OnDocumentItemDetached();
        ((IDocumentItemDetached)scope).OnDocumentItemDetached();
        ((IDocumentItemDetached)xy).OnDocumentItemDetached();
        ((IDocumentItemDetached)led).OnDocumentItemDetached();
        ((IDocumentItemDetached)meter).OnDocumentItemDetached();
        ((IDocumentItemDetached)choice).OnDocumentItemDetached();
        ((IDocumentItemDetached)boolean).OnDocumentItemDetached();
        ((IDocumentItemDetached)slider).OnDocumentItemDetached();
    }
}
