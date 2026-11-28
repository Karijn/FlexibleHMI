using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CommunicationManager.Interfaces;
using CommunicationManager.UI;
using PropertyManager;
using PropertyManager.Interfaces;
using PropertyManager.UI;
using RuntimeManager = CommunicationManager.CommunicationManager;

internal static class ComplexMessageChecks
{
    private sealed class Device : ISerialPortDevice
    {
        public event EventHandler<CommunicationMessageEventArgs>? MessageReceived;
        public event EventHandler<CommunicationMessageEventArgs>? MessageSent { add { } remove { } }
        public event EventHandler<CommunicationErrorEventArgs>? ErrorOccurred { add { } remove { } }
        public IReadOnlyList<string> GetPortNames() => ["test"];
        public void Open(string portName, int baudRate) { }
        public void Close() { }
        public void Dispose() { }
        public List<string> Sent { get; } = [];
        public void WriteLine(string message) => Sent.Add(message);
        public void Receive(string line) => MessageReceived?.Invoke(this, new CommunicationMessageEventArgs(line));
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        var device = new Device();
        using var runtime = new RuntimeManager(variables, registry, device);
        var manager = new CommunicationManagerViewModel(() => runtime, variables, new DirectMessageHistoryStore());
        var channel = manager.Channels[0];
        channel.PortName = "test";
        var view = new CommunicationManagerView { DataContext = manager };
        var window = new Window { Content = view, Width = 900, Height = 800, ShowInTaskbar = false };
        var log = new CommunicationLogView { DataContext = manager };
        var logWindow = new Window { Content = log, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        logWindow.Show();
        channel.StartCommand.Execute(null);
        Task.Run(() => device.Receive("!Device:{\"x\":1,\"name\":\"A\",\"samples\":[1,2.5],\"nested\":{\"enabled\":true}}" )).GetAwaiter().GetResult();
        Pump();
        Check(!variables.GetVariableNames().Contains("Device") && channel.Mappings.Count == 0, "complex discovery waits for review");
        var review = channel.PendingComplexValues.Single();
        Check(review.Structs.Count == 2 && review.TypeName == "DeviceType", "nested struct inference");
        Check(review.Structs[0].Fields.Single(field => field.Name == "samples").TypeName == "Double[]", "numeric array promotion");
        var logButton = Descendants(log).OfType<Button>().Single(button => Equals(button.Content, "Create property") && ReferenceEquals(button.DataContext, review));
        Check(logButton.Command is not null && logButton.Command.CanExecute(logButton.CommandParameter), "log offers the same pending review");
        Check(Descendants(view).OfType<Button>().Where(button => Equals(button.Content, "Remove type") && button.DataContext is ComplexMessageStruct).All(button => button.Command is not null), "struct editor commands bind");
        device.Receive("!Device:{\"x\":99}");
        Check(channel.PendingComplexValues.Count == 1, "repeat message does not create multiple reviews");
        Pump();
        var create = Descendants(view).OfType<Button>().Single(button => Equals(button.Content, "Create property") && ReferenceEquals(button.DataContext, review));
        Check(create.Command is not null && create.Command.CanExecute(create.CommandParameter), "review button command binding");
        create.Command!.Execute(create.CommandParameter);
        Pump();
        Check(variables.TryGet<StructValue>("Device", out var structure) && structure is not null && (int)structure.Fields["x"]! == 1, "first reviewed struct stored");
        Check(channel.PendingComplexValues.Count == 0 && channel.Mappings.Single().ExternalName == "Device", "review creates route and mapping");
        Check(manager.SaveDocumentData().GetProperty("Channels")[0].GetProperty("Mappings")[0].GetProperty("PropertyName").GetString() == "Device", "reviewed mapping is persisted");
        device.Receive("!Device:{\"x\":3,\"name\":\"B\",\"samples\":[4,5],\"nested\":{\"enabled\":false}}");
        Check(variables.Get<StructValue>("Device").Fields["x"] is 3, "later messages update typed struct");

        registry.SaveDefinition(new StructTypeDefinition("Predefined", [new StructFieldDefinition("x", "Integer")]));
        device.Receive("!Reuse:{\"x\":4}");
        Pump();
        var reuse = channel.PendingComplexValues.Single();
        var originalType = reuse.TypeName;
        reuse.Structs.Single().Fields.Single().TypeName = "Double";
        var managerMode = Descendants(view).OfType<CheckBox>().Single(box => Equals(box.Content, "Use an existing struct type") && ReferenceEquals(box.DataContext, reuse));
        var logMode = Descendants(log).OfType<CheckBox>().Single(box => Equals(box.Content, "Use an existing struct type") && ReferenceEquals(box.DataContext, reuse));
        Check(managerMode.IsVisible && logMode.IsVisible, "existing type option is available in both review surfaces");
        managerMode.IsChecked = true;
        Pump();
        var managerTypes = Descendants(view).OfType<ComboBox>().Single(box => ReferenceEquals(box.DataContext, reuse) && ReferenceEquals(box.ItemsSource, reuse.ExistingStructTypes));
        Check(managerTypes.IsVisible && managerTypes.Items.Contains("Predefined"), "predefined type appears in manager selector");
        channel.AcceptComplexValueCommand.Execute(reuse);
        Check(!variables.GetVariableNames().Contains("Reuse") && reuse.Error.Contains("Select"), "existing mode requires a selection");
        managerTypes.SelectedItem = "Predefined";
        Check(reuse.TypeName == "Predefined", "selection sets property type");
        reuse.TypeName = "PredefinedExtra";
        channel.AcceptComplexValueCommand.Execute(reuse);
        Check(!variables.GetVariableNames().Contains("Reuse") && reuse.Error.Contains("selected struct type"), "edited type must refer to the selected struct");
        reuse.TypeName = "Predefined";
        logMode.IsChecked = false;
        Check(reuse.TypeName == originalType && reuse.Structs.Single().Fields.Single().TypeName == "Double", "switching back restores proposed type and edits");
        logMode.IsChecked = true;
        Pump();
        var logTypes = Descendants(log).OfType<ComboBox>().Single(box => ReferenceEquals(box.DataContext, reuse) && ReferenceEquals(box.ItemsSource, reuse.ExistingStructTypes));
        Check(logTypes.IsVisible && Equals(logTypes.SelectedItem, "Predefined"), "log selector shares the selected type");
        var definitionsBeforeReuse = registry.GetDefinitions().Count;
        var reuseCreate = Descendants(log).OfType<Button>().Single(button => Equals(button.Content, "Create property") && ReferenceEquals(button.DataContext, reuse));
        reuseCreate.Command!.Execute(reuseCreate.CommandParameter);
        Check(variables.Get<StructValue>("Reuse").TypeName == "Predefined" && variables.Get<StructValue>("Reuse").Fields["x"] is 4 && registry.GetDefinitions().Count == definitionsBeforeReuse, "existing type creates property without saving proposed definitions");
        device.Receive("!Reuse:{\"x\":8}");
        Check(variables.Get<StructValue>("Reuse").Fields["x"] is 8, "existing type property receives later updates");

        device.Receive("!ReuseArray:[{\"x\":1},{\"x\":2}]");
        var reuseArray = channel.PendingComplexValues.Single();
        reuseArray.UseExistingStructType = true;
        reuseArray.SelectedExistingStructType = "Predefined";
        Check(reuseArray.TypeName == "Predefined[]", "array selection suggests an array of the predefined type");
        channel.AcceptComplexValueCommand.Execute(reuseArray);
        Check(variables.Get<ArrayValue>("ReuseArray").ElementTypeName == "Predefined" && variables.Get<ArrayValue>("ReuseArray").Items.Count == 2, "array uses predefined struct type");
        device.Receive("!ReuseEmpty:[]");
        var reuseEmpty = channel.PendingComplexValues.Single();
        reuseEmpty.UseExistingStructType = true;
        reuseEmpty.SelectedExistingStructType = "Predefined";
        channel.AcceptComplexValueCommand.Execute(reuseEmpty);
        Check(variables.Get<ArrayValue>("ReuseEmpty").ElementTypeName == "Predefined", "empty array can use an existing type");
        device.Receive("!ReuseNested:[[ {\"x\":1} ]]");
        var reuseNested = channel.PendingComplexValues.Single();
        reuseNested.UseExistingStructType = true;
        reuseNested.SelectedExistingStructType = "Predefined";
        Check(reuseNested.TypeName == "Predefined[][]", "nested array suffix is inferred");
        channel.AcceptComplexValueCommand.Execute(reuseNested);
        Check(variables.Get<ArrayValue>("ReuseNested").ElementTypeName == "Predefined[]", "nested arrays use predefined struct type");

        device.Receive("!Incompatible:{\"x\":\"bad\"}");
        var incompatible = channel.PendingComplexValues.Single();
        incompatible.UseExistingStructType = true;
        incompatible.SelectedExistingStructType = "Predefined";
        channel.AcceptComplexValueCommand.Execute(incompatible);
        Check(!variables.GetVariableNames().Contains("Incompatible") && !string.IsNullOrEmpty(incompatible.Error), "incompatible existing type reports validation error without creating property");
        channel.DismissComplexValueCommand.Execute(incompatible);

        device.Receive("!RefreshType:{\"x\":9}");
        Pump();
        var refresh = channel.PendingComplexValues.Single();
        registry.SaveDefinition(new StructTypeDefinition("AddedLater", [new StructFieldDefinition("x", "Integer")]));
        refresh.UseExistingStructType = true;
        Pump();
        var refreshCombo = Descendants(log).OfType<ComboBox>().Single(box => ReferenceEquals(box.DataContext, refresh) && ReferenceEquals(box.ItemsSource, refresh.ExistingStructTypes));
        refreshCombo.IsDropDownOpen = true;
        Pump();
        Check(refresh.ExistingStructTypes.Contains("AddedLater"), "opening selector refreshes types added during review");
        refreshCombo.SelectedItem = "AddedLater";
        refreshCombo.IsDropDownOpen = false;
        registry.SaveDefinition(new StructTypeDefinition("AnotherType", []));
        refreshCombo.IsDropDownOpen = true;
        Pump();
        Check(refresh.SelectedExistingStructType == "AddedLater" && refresh.TypeName == "AddedLater" && refresh.ExistingStructTypes.Contains("AnotherType"), "refresh preserves the selected type");
        refreshCombo.IsDropDownOpen = false;
        registry.RemoveDefinition("AddedLater");
        channel.AcceptComplexValueCommand.Execute(refresh);
        Check(!variables.GetVariableNames().Contains("RefreshType") && refresh.Error.Contains("available existing"), "removed type is rejected explicitly");
        channel.DismissComplexValueCommand.Execute(refresh);

        device.Receive("!Numbers:[]");
        var empty = channel.PendingComplexValues.Single();
        channel.AcceptComplexValueCommand.Execute(empty);
        Check(!variables.GetVariableNames().Contains("Numbers") && !string.IsNullOrEmpty(empty.Error), "empty array requires explicit type");
        empty.TypeName = "Integer[]";
        Pump();
        var createFromLog = Descendants(log).OfType<Button>().Single(button => Equals(button.Content, "Create property") && ReferenceEquals(button.DataContext, empty));
        createFromLog.Command!.Execute(createFromLog.CommandParameter);
        Check(variables.Get<ArrayValue>("Numbers").Items.Count == 0, "empty array created from log after explicit type");
        device.Receive("!Numbers:[1,2]");
        Check(variables.Get<ArrayValue>("Numbers").Items.Count == 2, "typed array receives updates");

        device.Receive("!Bits:[0,1,\"0\",\"1\"]");
        var bits = channel.PendingComplexValues.Single();
        bits.TypeName = "Boolean[]";
        channel.AcceptComplexValueCommand.Execute(bits);
        Check(variables.Get<ArrayValue>("Bits").Items.SequenceEqual(new object[] { false, true, false, true }), "numeric and string binary digits parse in Boolean arrays");
        device.Receive("!Bits:[1,0]");
        Check(variables.Get<ArrayValue>("Bits").Items.SequenceEqual(new object[] { true, false }), "Boolean arrays accept binary digit updates");
        device.Receive("!Bits:[2]");
        Check(variables.Get<ArrayValue>("Bits").Items.SequenceEqual(new object[] { true, false }) && channel.Status.Contains("invalid"), "invalid Boolean array digits are rejected without changing the property");
        device.Receive("!Flags:{\"enabled\":1}");
        var flags = channel.PendingComplexValues.Single();
        flags.Structs.Single().Fields.Single().TypeName = "Boolean";
        channel.AcceptComplexValueCommand.Execute(flags);
        Check(variables.Get<StructValue>("Flags").Fields["enabled"] is true, "numeric digit parses in Boolean struct field");
        device.Receive("!Flags:{\"enabled\":0}");
        Check(variables.Get<StructValue>("Flags").Fields["enabled"] is false, "Boolean struct field updates from zero");

        device.Receive("!Points:[{\"x\":1},{\"x\":2.5}]");
        var points = channel.PendingComplexValues.Single();
        points.Structs.Single().Fields.Single().TypeName = "Double";
        channel.AcceptComplexValueCommand.Execute(points);
        Check(variables.Get<ArrayValue>("Points").Items.Count == 2 && registry.GetDefinitions().Single(item => item.Name == points.Structs.Single().Name).Fields.Single().TypeName == "Double", "editable inferred array-of-struct schema");

        device.Receive("!Mixed:[1,\"wrong\"]");
        var mixed = channel.PendingComplexValues.Single();
        channel.AcceptComplexValueCommand.Execute(mixed);
        Check(!variables.GetVariableNames().Contains("Mixed") && !string.IsNullOrEmpty(mixed.Error), "heterogeneous values rejected without creating property");
        channel.AcceptComplexValueAsTextCommand.Execute(mixed);
        Check(variables.Get<string>("Mixed") == "[1,\"wrong\"]", "complex JSON can remain text");
        variables.Set("ExistingJson", "old");
        device.Receive("!ExistingJson:[1,2]");
        device.Receive("!Unclosed:[not-json");
        Check(variables.Get<string>("ExistingJson") == "[1,2]" && !variables.GetVariableNames().Contains("Unclosed"), "existing property updates while new text awaits review");
        var unclosed = channel.PendingComplexValues.Single();
        Check(!unclosed.IsComplex && unclosed.TypeName == "String", "non-JSON text is proposed as a string");
        channel.AcceptComplexValueCommand.Execute(unclosed);
        Check(variables.Get<string>("Unclosed") == "[not-json", "approved text is stored");

        device.Receive("!ScalarFromLog:123");
        Pump();
        var scalarFromLog = channel.PendingComplexValues.Single();
        var scalarLogButton = Descendants(log).OfType<Button>().Single(button => Equals(button.Content, "Save as text") && ReferenceEquals(button.DataContext, scalarFromLog));
        var scalarManagerButton = Descendants(view).OfType<Button>().Single(button => Equals(button.Content, "Create property") && ReferenceEquals(button.DataContext, scalarFromLog));
        Check(scalarLogButton.Command is not null && scalarLogButton.Command.CanExecute(scalarLogButton.CommandParameter) && scalarManagerButton.Command is not null && scalarManagerButton.Command.CanExecute(scalarManagerButton.CommandParameter), "both review surfaces bind scalar commands");
        scalarLogButton.Command!.Execute(scalarLogButton.CommandParameter);
        Check(variables.Get<string>("ScalarFromLog") == "123", "scalar can be saved as text from log");

        foreach (var digit in new[] { "0", "1" })
        {
            device.Receive($"!Binary{digit}:{digit}");
            Pump();
            var binary = channel.PendingComplexValues.Single();
            Check(binary.TypeName == "Integer" && binary.CanChooseBinaryBoolean, "binary value retains integer suggestion and offers Boolean");
            var managerChoice = Descendants(view).OfType<Button>().Single(button => Equals(button.Content, "Use Boolean (0 = false, 1 = true)") && ReferenceEquals(button.DataContext, binary));
            var logChoice = Descendants(log).OfType<Button>().Single(button => Equals(button.Content, "Use Boolean (0 = false, 1 = true)") && ReferenceEquals(button.DataContext, binary));
            Check(managerChoice.IsVisible && logChoice.IsVisible && managerChoice.Command is not null && logChoice.Command is not null, "Boolean choice is visible and bound in both review surfaces");
            var choice = digit == "0" ? managerChoice : logChoice;
            choice.Command!.Execute(choice.CommandParameter);
            Check(binary.TypeName == "Boolean" && !variables.GetVariableNames().Contains($"Binary{digit}"), "Boolean choice changes type without bypassing approval");
            channel.AcceptComplexValueCommand.Execute(binary);
            Check(variables.Get<bool>($"Binary{digit}") == (digit == "1"), "approved Boolean property stores the binary value");
        }
        device.Receive("!Binary0:1");
        device.Receive("!Binary1:0");
        Check(variables.Get<bool>("Binary0") && !variables.Get<bool>("Binary1"), "mapped Boolean properties update from both binary digits");
        device.Receive("!Binary0:2");
        Check(variables.Get<bool>("Binary0") && channel.Status.Contains("not a valid value"), "invalid Boolean digit reports an error and preserves the value");

        device.Receive("!Conflict:{\"v\":1}");
        var conflict = channel.PendingComplexValues.Single();
        variables.Set("Conflict", 42);
        channel.AcceptComplexValueCommand.Execute(conflict);
        Check(variables.Get<int>("Conflict") == 42 && conflict.Error.Contains("already exists") && registry.GetDefinitions().All(item => item.Name != "ConflictType"), "conflict does not overwrite property or add type");
        channel.DismissComplexValueCommand.Execute(conflict);
        device.Receive("!Conflict:{\"v\":2}");
        Check(channel.PendingComplexValues.Count == 0 && variables.Get<int>("Conflict") == 42, "dismiss suppresses messages until reconnect");
        device.Receive("!Racing:{\"v\":1}");
        var racing = channel.PendingComplexValues.Single();
        EventHandler addCompetingProperty = (_, _) => variables.TryAdd("Racing", 12);
        registry.Changed += addCompetingProperty;
        channel.AcceptComplexValueCommand.Execute(racing);
        registry.Changed -= addCompetingProperty;
        Check(variables.Get<int>("Racing") == 12 && racing.Error.Contains("already exists") && registry.GetDefinitions().All(item => item.Name != "RacingType"), "atomic property creation rolls back unused proposed type after a name race");
        channel.DismissComplexValueCommand.Execute(racing);
        var staleDefinitions = registry.GetDefinitions();
        registry.SaveDefinition(new StructTypeDefinition("ExternalType", []));
        try
        {
            registry.AddDefinitions([new StructTypeDefinition("NewType", [])], staleDefinitions);
            throw new Exception("A stale definition snapshot must be rejected.");
        }
        catch (InvalidOperationException exception)
        {
            Check(exception.Message.Contains("changed") && registry.GetDefinitions().Any(item => item.Name == "ExternalType") && registry.GetDefinitions().All(item => item.Name != "NewType"), "concurrent definition changes are not overwritten");
        }
        var snapshot = new VariableHandlerDocumentProperties(variables, registry).GetProperties();
        var restoredVariables = new VariableHandler();
        var restoredRegistry = new StructTypeRegistry(restoredVariables);
        new VariableHandlerDocumentProperties(restoredVariables, restoredRegistry).LoadProperties(snapshot);
        Check(restoredVariables.Get<StructValue>("Device").Fields["x"] is 3 && restoredVariables.Get<ArrayValue>("Numbers").Items.Count == 2, "reviewed definitions and values survive document round trip");
        Check(restoredVariables.Get<StructValue>("Reuse").TypeName == "Predefined" && restoredVariables.Get<ArrayValue>("ReuseArray").ElementTypeName == "Predefined", "properties using existing types survive document round trip");
        device.Receive("!Pending:[1,2]");
        Check(channel.PendingComplexValues.Count == 1, "pending before disconnect");
        channel.StopCommand.Execute(null);
        Check(channel.PendingComplexValues.Count == 0 && channel.Status.Contains("discarded"), "disconnect discards pending review");
        channel.StartCommand.Execute(null);
        Task.Run(() => device.Receive("!Old:[1]")).GetAwaiter().GetResult();
        channel.StopCommand.Execute(null);
        channel.StartCommand.Execute(null);
        Task.Run(() => device.Receive("!Old:[1]")).GetAwaiter().GetResult();
        Pump();
        Check(channel.PendingComplexValues.Count == 1, "stale queued notifications do not duplicate reviews after reconnect");
        channel.StopCommand.Execute(null);
        logWindow.Close();
        window.Close();
        channel.Dispose();
        CheckConcurrentDiscovery();
        CheckReviewLimit();
        CheckScalarReviews();
        CheckArrayStructMapping();
    }

    private static void CheckArrayStructMapping()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        registry.SaveDefinition(new StructTypeDefinition("Verctor3D", [new("x", "Double"), new("y", "Double"), new("z", "Double")]));
        var device = new Device();
        var manager = new CommunicationManagerViewModel(() => new RuntimeManager(variables, registry, device), variables, new DirectMessageHistoryStore());
        var channel = manager.Channels[0];
        channel.PortName = "test";
        var view = new CommunicationManagerView { DataContext = manager };
        var log = new CommunicationLogView { DataContext = manager };
        var window = new Window { Content = view, Width = 900, Height = 800, ShowInTaskbar = false };
        var logWindow = new Window { Content = log, Width = 900, Height = 800, ShowInTaskbar = false };
        window.Show();
        logWindow.Show();
        channel.StartCommand.Execute(null);
        device.Receive("!gyro:[0.01038471, -0.029321532, -0.00381790768]");
        Pump();
        var review = channel.PendingComplexValues.Single();
        var useExisting = Descendants(log).OfType<CheckBox>().Single(box => Equals(box.Content, "Use an existing struct type") && ReferenceEquals(box.DataContext, review));
        useExisting.IsChecked = true;
        Pump();
        var selector = Descendants(log).OfType<ComboBox>().Single(box => ReferenceEquals(box.DataContext, review) && ReferenceEquals(box.ItemsSource, review.ExistingStructTypes));
        selector.SelectedItem = "Verctor3D";
        var mapArray = Descendants(log).OfType<CheckBox>().Single(box => Equals(box.Content, "Map this array to one struct") && ReferenceEquals(box.DataContext, review));
        Check(mapArray.IsEnabled && mapArray.IsVisible, "array-to-struct option is available in the log");
        mapArray.IsChecked = true;
        Pump();
        Check(review.TypeName == "Verctor3D" && review.ArrayMapping is not null, "array review allows selecting a struct instead of an array of structs");
        var mapping = review.ArrayMapping!;
        Check(mapping.Fields.Select(field => field.Index).SequenceEqual(new[] { "0", "1", "2" }), "field order suggests array indexes");
        Check(Descendants(view).OfType<ArrayStructMappingView>().Any(editor => ReferenceEquals(editor.DataContext, mapping) && editor.IsVisible) &&
              Descendants(log).OfType<ArrayStructMappingView>().Any(editor => ReferenceEquals(editor.DataContext, mapping) && editor.IsVisible), "array mapping editor appears on both surfaces");
        mapping.Fields[0].Index = "1";
        channel.AcceptComplexValueCommand.Execute(review);
        Check(!variables.GetVariableNames().Contains("gyro") && review.Error.Contains("only once"), "duplicate field indexes are rejected during review");
        mapping.Fields[0].Index = "2";
        mapping.Fields[2].Index = "0";
        mapping.SendAsArray = true;
        channel.AcceptComplexValueCommand.Execute(review);
        var value = variables.Get<StructValue>("gyro");
        Check((double)value.Fields["x"]! == -0.00381790768 && (double)value.Fields["y"]! == -0.029321532 && (double)value.Fields["z"]! == 0.01038471, "gyroscope values use edited indexes");
        Check(channel.Mappings.Single().ArrayMapping is not null, "discovered route retains the mapping");
        device.Receive("!gyro:[1,2,3,99]");
        Check((double)variables.Get<StructValue>("gyro").Fields["x"]! == 3 && (double)variables.Get<StructValue>("gyro").Fields["z"]! == 1, "later messages map indexes and ignore extra elements");
        device.Receive("!gyro:[1,2]");
        Check(channel.Status.Contains("missing") && (double)variables.Get<StructValue>("gyro").Fields["x"]! == 3, "short arrays report an error without changing the property");
        device.Receive("!gyro:[1,2,\"bad\"]");
        Check(channel.Status.Contains("invalid") && (double)variables.Get<StructValue>("gyro").Fields["x"]! == 3, "incompatible values do not change the property");
        channel.StopCommand.Execute(null);
        var route = channel.Mappings.Single();
        route.SendUpdates = true;
        channel.StartCommand.Execute(null);
        Check(device.Sent.Last() == "!gyro:[1,2,3]", "outgoing array respects index mapping");
        var snapshot = manager.SaveDocumentData();
        channel.StopCommand.Execute(null);
        manager.LoadDocumentData(snapshot);
        channel = manager.Channels.Single();
        Check(channel.Mappings.Single().ArrayMapping!.Fields[0].Index == "2" && channel.Mappings.Single().ArrayMapping!.SendAsArray, "mapping and outgoing choice survive document reload");
        channel.StartCommand.Execute(null);
        device.Receive("!gyro:[4,5,6]");
        Check((double)variables.Get<StructValue>("gyro").Fields["x"]! == 6, "reloaded mapping applies incoming updates");
        channel.StopCommand.Execute(null);
        route = channel.Mappings.Single();
        route.ArrayMapping!.SendAsArray = false;
        channel.StartCommand.Execute(null);
        Check(device.Sent.Last().Contains("\"x\":6"), "outgoing object format remains selectable");
        channel.StopCommand.Execute(null);
        route.ArrayMapping.Fields[0].Index = "4";
        route.ArrayMapping.SendAsArray = true;
        channel.StartCommand.Execute(null);
        Check(device.Sent.Last() == "!gyro:[4,5,null,null,6]", "unmapped outbound positions are null");
        channel.StopCommand.Execute(null);
        route.ArrayMapping.Fields[0].Index = "1";
        channel.StartCommand.Execute(null);
        Check(!channel.IsRunning && channel.Status.Contains("only once"), "duplicate indexes reject connection with an explicit error");
        route.ArrayMapping.Fields[0].Index = "invalid";
        channel.StartCommand.Execute(null);
        Check(!channel.IsRunning && channel.Status.Contains("index"), "invalid index text is reported");
        route.ArrayMapping.Fields[0].Index = "4096";
        try
        {
            manager.SaveDocumentData();
            throw new Exception("Out-of-range indexes must not be persisted.");
        }
        catch (System.IO.InvalidDataException) { }
        route.ArrayMapping.Fields[0].Index = "invalid";
        channel.ConfigureArrayMappingCommand.Execute(route);
        Check(route.ArrayMapping.Fields[0].Index == "invalid" && channel.Status.Contains("Remove"), "setup does not silently overwrite an existing mapping");
        channel.RemoveArrayMappingCommand.Execute(route);
        channel.ConfigureArrayMappingCommand.Execute(route);
        Check(route.ArrayMapping is not null && route.ArrayMapping.Fields.Select(field => field.Index).SequenceEqual(new[] { "0", "1", "2" }), "existing struct routes can be configured from field order");
        channel.StartCommand.Execute(null);
        device.Receive("!gyro:[7,8,9]");
        Check((double)variables.Get<StructValue>("gyro").Fields["x"]! == 7 && (double)variables.Get<StructValue>("gyro").Fields["z"]! == 9, "manually configured mapping updates an existing property");
        route.ArrayMapping!.Fields[0].Index = "2";
        route.ArrayMapping.Fields[2].Index = "0";
        device.Receive("!gyro:[1,2,3]");
        Check((double)variables.Get<StructValue>("gyro").Fields["x"]! == 1, "unapplied array mapping edits do not affect active routes");
        channel.ApplyMappingsCommand.Execute(null);
        device.Receive("!gyro:[4,5,6]");
        Check((double)variables.Get<StructValue>("gyro").Fields["x"]! == 6, "applying array mapping edits changes a live route");
        channel.RemoveArrayMappingCommand.Execute(route);
        Check(route.ArrayMapping is null, "array mapping can be removed from a live draft");
        channel.ConfigureArrayMappingCommand.Execute(route);
        Check(route.ArrayMapping is not null, "array mapping can be configured while connected");
        channel.StopCommand.Execute(null);
        window.Close();
        logWindow.Close();
        channel.Dispose();
    }

    private static void CheckScalarReviews()
    {
        var variables = new VariableHandler();
        var device = new Device();
        using var runtime = new RuntimeManager(variables, new StructTypeRegistry(variables), device);
        var manager = new CommunicationManagerViewModel(() => runtime, variables, new DirectMessageHistoryStore());
        var channel = manager.Channels[0];
        channel.PortName = "test";
        channel.StartCommand.Execute(null);
        device.Receive("!Empty:   ");
        Check(channel.PendingComplexValues.Count == 0 && !variables.GetVariableNames().Contains("Empty"), "empty arguments do not create reviews");
        variables.Set("ExistingScalar", 1);
        device.Receive("!ExistingScalar:7");
        Check(variables.Get<int>("ExistingScalar") == 7 && channel.PendingComplexValues.Count == 0 && channel.Mappings.Any(mapping => mapping.ExternalName == "ExistingScalar"), "existing same-name property updates without review");
        var cases = new (string Name, string Text, string Type)[]
        {
            ("IntegerValue", "42", "Integer"),
            ("DoubleValue", "3.25", "Double"),
            ("BooleanValue", "true", "Boolean"),
            ("StringValue", "hello", "String"),
            ("DateValue", "2026-11-28T15:00:00", "DateTime"),
            ("TimeValue", "01:30:00", "TimeSpan"),
            ("ColorValue", "#FF112233", "Color")
        };
        foreach (var item in cases)
        {
            device.Receive($"!{item.Name}:{item.Text}");
            var review = channel.PendingComplexValues.Single();
            Check(!review.IsComplex && review.TypeName == item.Type && !variables.GetVariableNames().Contains(item.Name), $"{item.Type} is proposed before creation");
            channel.AcceptComplexValueCommand.Execute(review);
            Check(channel.PendingComplexValues.Count == 0 && channel.Mappings.Any(mapping => mapping.ExternalName == item.Name), $"approved {item.Type} has a mapping");
        }
        Check(variables.Get<int>("IntegerValue") == 42 && variables.Get<double>("DoubleValue") == 3.25 && variables.Get<bool>("BooleanValue") &&
              variables.Get<string>("StringValue") == "hello" && variables.Get<DateTime>("DateValue").Year == 2026 &&
              variables.Get<TimeSpan>("TimeValue") == TimeSpan.FromMinutes(90) && variables.Get<System.Drawing.Color>("ColorValue").ToArgb() == unchecked((int)0xFF112233), "approved scalar values use protocol conversions");
        device.Receive("!IntegerValue:43");
        Check(variables.Get<int>("IntegerValue") == 43 && channel.PendingComplexValues.Count == 0, "approved route updates automatically");
        device.Receive("!Rejected:12");
        var rejected = channel.PendingComplexValues.Single();
        device.Receive("!Rejected:99");
        Check(channel.PendingComplexValues.Count == 1 && rejected.Json == "12", "repeated scalar messages preserve the first value");
        channel.DismissComplexValueCommand.Execute(rejected);
        device.Receive("!Rejected:5");
        Check(!variables.GetVariableNames().Contains("Rejected") && channel.PendingComplexValues.Count == 0 && channel.Mappings.All(mapping => mapping.ExternalName != "Rejected"), "rejection suppresses property and mapping");
        device.Receive("!Invalid:hello");
        var invalid = channel.PendingComplexValues.Single();
        invalid.TypeName = "Integer";
        channel.AcceptComplexValueCommand.Execute(invalid);
        Check(!variables.GetVariableNames().Contains("Invalid") && invalid.Error.Contains("not a valid"), "invalid scalar type is reported without adding a property");
        invalid.TypeName = "String";
        channel.AcceptComplexValueCommand.Execute(invalid);
        Check(variables.Get<string>("Invalid") == "hello", "corrected scalar review can be approved");
        device.Receive("!Edited:0");
        var edited = channel.PendingComplexValues.Single();
        Check(edited.TypeName == "Integer", "integer inference precedes double inference");
        edited.TypeName = "Double";
        channel.AcceptComplexValueCommand.Execute(edited);
        Check(variables.Get<double>("Edited") == 0d, "a compatible edited scalar type is used");
        device.Receive("!NotBinary:2");
        var notBinary = channel.PendingComplexValues.Single();
        Check(!notBinary.CanChooseBinaryBoolean && !notBinary.ChooseBinaryBooleanCommand.CanExecute(null), "other numbers do not offer Boolean");
        notBinary.TypeName = "Boolean";
        channel.AcceptComplexValueCommand.Execute(notBinary);
        Check(!variables.GetVariableNames().Contains("NotBinary") && !string.IsNullOrEmpty(notBinary.Error), "invalid Boolean creation is reported");
        channel.DismissComplexValueCommand.Execute(notBinary);
        device.Receive("!Quoted:  \"hello\"  ");
        channel.AcceptComplexValueCommand.Execute(channel.PendingComplexValues.Single());
        Check(variables.Get<string>("Quoted") == "\"hello\"", "string values retain quotes after protocol whitespace trimming");
        device.Receive("!Contended:2");
        var contended = channel.PendingComplexValues.Single();
        variables.Set("Contended", 99);
        channel.AcceptComplexValueCommand.Execute(contended);
        Check(variables.Get<int>("Contended") == 99 && contended.Error.Contains("already exists"), "approval does not overwrite a concurrently added property");
        channel.DismissComplexValueCommand.Execute(contended);
        channel.StopCommand.Execute(null);
        channel.StartCommand.Execute(null);
        device.Receive("!Rejected:8");
        Check(channel.PendingComplexValues.Single().ExternalName == "Rejected", "dismissed scalar can be reviewed after reconnect");
        channel.Dispose();
    }

    private static void CheckReviewLimit()
    {
        var variables = new VariableHandler();
        var device = new Device();
        using var runtime = new RuntimeManager(variables, new StructTypeRegistry(variables), device);
        var discovered = new List<string>();
        var errors = new List<string>();
        runtime.ComplexValueDiscovered += (_, item) => discovered.Add(item.ExternalName);
        runtime.ErrorOccurred += (_, error) => errors.Add(error.Message);
        runtime.Start("test", 9600, []);
        for (var index = 0; index < 100; index++) device.Receive($"!N{index}:{(index % 2 == 0 ? "[]" : "42")}");
        runtime.DismissComplexValue("N0");
        device.Receive("!N100:42");
        Check(discovered.Count == 100 && errors.Any(error => error.Contains("limit of 100")), "pending and ignored scalar and complex names share the session limit");
        runtime.Stop();
        runtime.Start("test", 9600, []);
        device.Receive("!N100:42");
        Check(discovered.Count == 101 && discovered[^1] == "N100", "reconnect resets message-name limit");
    }

    private static void CheckConcurrentDiscovery()
    {
        var variables = new VariableHandler();
        variables.Set("Scalar", 1);
        using var barrier = new Barrier(2);
        variables.VariableChanged += (_, change) =>
        {
            if ((change.Name == "Complex" || change.Name == "Scalar") && !barrier.SignalAndWait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("Concurrent property changes did not reach the barrier.");
        };
        var registry = new StructTypeRegistry(variables);
        var firstDevice = new Device();
        var secondDevice = new Device();
        using var first = new RuntimeManager(variables, registry, firstDevice);
        using var second = new RuntimeManager(variables, registry, secondDevice);
        first.Start("first", 9600, []);
        second.Start("second", 9600, [new CommunicationPropertyRoute("Scalar", "Scalar", false)]);
        firstDevice.Receive("!Complex:{\"value\":1}");
        var definition = new StructTypeDefinition("ConcurrentType", [new StructFieldDefinition("value", "Integer")]);
        var accept = Task.Run(() => first.AcceptComplexValue("Complex", "ConcurrentType", [definition]));
        var discover = Task.Run(() => secondDevice.Receive("!Scalar:2"));
        Check(Task.WhenAll(accept, discover).Wait(TimeSpan.FromSeconds(10)), "concurrent complex acceptance and scalar discovery must not deadlock");
        Check(variables.Get<StructValue>("Complex").Fields["value"] is 1 && variables.Get<int>("Scalar") == 2, "concurrent discoveries preserve both values");
    }
}
