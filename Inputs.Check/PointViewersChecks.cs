using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using PointViewers;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class PointViewersChecks
{
    public static void Run()
    {
        var registry = new StructTypeRegistry(new VariableHandler());
        var v2 = registry.ParseValue("Vector2", "{\"X\":1,\"Y\":2}");
        var v3 = registry.ParseValue("Vector3", "{\"X\":1,\"Y\":2,\"Z\":3}");
        Check(PointData.TryFromValue(new ArrayValue("Vector2", [v2]), 2, out var p2, out var error) && p2.Single().X == 1 && error == "", "Vector2 arrays convert");
        Check(PointData.TryFromValue(new ArrayValue("Vector3", [v3]), 3, out var p3, out _) && p3.Single().Z == 3, "Vector3 arrays convert");
        Check(PointData.TryFromValue(new MatrixValue(2, 2, [0, 1, 2, 3]), 2, out var m2, out _) && m2.Length == 2, "2-column matrix converts");
        Check(PointData.TryFromValue(new MatrixValue(2, 3, [0, 1, 2, 3, 4, 5]), 3, out var m3, out _) && m3[1].Z == 5, "3-column matrix converts");
        Check(!PointData.TryFromValue(new MatrixValue(1, 3, [1, 2, 3]), 2, out _, out error) && error.Contains("columns"), "wrong matrix shape reports error");
        Check(PointData.TryParseJson("[[1,2],{\"X\":3,\"Y\":4}]", 2, out var direct, out error) && direct.Length == 2 && error == "", "direct JSON supports arrays and objects");
        Check(!PointData.TryParseJson("[{\"X\":1}]", 2, out _, out error) && error.Contains("required"), "incomplete point reports error");
        CheckPointCloudDepth();

        var variables = new VariableHandler();
        var twoArray = new ArrayValue("Vector2", [v2, registry.ParseValue("Vector2", "{\"X\":3,\"Y\":4}")]);
        var threeArray = new ArrayValue("Vector3", [v3]);
        variables.Set("Points2", twoArray);
        variables.Set("Points3", threeArray);
        variables.Set("Grid2", new MatrixValue(2, 2, [-1, -1, 1, 1]));
        variables.Set("Other", new ArrayValue("Integer", [1, 2]));
        var services = new ServiceCollection(); services.AddSingleton<IVariableHandler>(variables);
        var registrator = new PointViewersRegistrator(); registrator.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        var resources = new ResourceDictionary(); registrator.InitializeAddIn(provider, new DataTemplateManager(resources));
        Check(resources.Contains(new DataTemplateKey(typeof(Points2DViewModel))) && resources.Contains(new DataTemplateKey(typeof(Points3DViewModel))), "viewer document templates registered");
        Check(resources.Contains("Points2DDetails") && resources.Contains("Points3DDetails") && resources["Points2DMain"] is DataTemplate preview && preview.DataType is null, "viewer main preview templates are registered");
        var model2 = (Points2DViewModel)provider.GetRequiredKeyedService<TreeItemNode>("points-2d");
        var model3 = (Points3DViewModel)provider.GetRequiredKeyedService<TreeItemNode>("points-3d");
        model2.OnDocumentItemReattached(); model3.OnDocumentItemReattached();
        Check(model2.SourceNames.SequenceEqual(["Grid2", "Points2"]) && model3.SourceNames.SequenceEqual(["Points3"]), "compatible source names are filtered and sorted");
        model2.SourceProperty = "Points2"; model3.SourceProperty = "Points3";
        Check(model2.Points.Count == 2 && model3.Points.Single().Z == 3, "array bindings update points");
        Check(model2.GetPropertyReferences().Any(item => item.PropertyName == "Points2"), "point source participates in usage search");
        var dirty = 0; model2.DocumentDataChanged += (_, _) => dirty++;
        model2.PointSize = 9; model2.ShowAxes = false;
        var view2 = new PointViewerDocumentView { DataContext = model2 };
        var view3 = new PointViewerDocumentView { DataContext = model3 };
        var details = new PointViewerDetails { DataContext = model2 };
        var host = new StackPanel(); host.Children.Add(view2); host.Children.Add(view3); host.Children.Add(details);
        var window = new Window { Content = host, Width = 900, Height = 900, ShowInTaskbar = false }; window.Show();
        try
        {
            Pump();
            var plot2 = Descendants(view2).OfType<PointPlot>().Single();
            var plot3 = Descendants(view3).OfType<PointPlot>().Single();
            Check(plot2.Model == model2 && plot3.Model == model3, "plots bind to matching models");
            foreach (var (model, view) in new (PointViewerViewModel, PointViewerDocumentView)[] { (model2, view2), (model3, view3) })
            {
                var fitButton = Descendants(view).OfType<Button>().Single(button => Equals(button.Content, "Fit"));
                var resetButton = Descendants(view).OfType<Button>().Single(button => Equals(button.Content, "Reset"));
                Check(fitButton.Visibility == Visibility.Collapsed && resetButton.Visibility == Visibility.Collapsed, "command buttons are hidden by default");
                model.ShowFitButton = true; Pump();
                Check(fitButton.Visibility == Visibility.Visible, "Fit command can be enabled directly");
                model.ShowFitButton = false; variables.Set("ShowResetCommand", true);
                model.Bindings[nameof(PointViewerViewModel.ShowResetButton)].PropertyName = "ShowResetCommand"; Pump();
                Check(resetButton.Visibility == Visibility.Visible, "Reset command can be enabled by Boolean binding");
                variables.Set("ShowResetCommand", false); Pump();
                Check(resetButton.Visibility == Visibility.Collapsed, "Reset command follows live Boolean changes");
                var saved = model.SaveDocumentData();
                PointViewerViewModel restored = model.Dimensions == 2 ? new Points2DViewModel(variables) : new Points3DViewModel(variables);
                restored.LoadDocumentData(saved);
                Check(!restored.ShowFitButton && !restored.ShowResetButton && restored.Bindings[nameof(PointViewerViewModel.ShowResetButton)].PropertyName == "ShowResetCommand", "command options and source binding persist");
                model.Bindings[nameof(PointViewerViewModel.ShowResetButton)].PropertyName = "";
            }
            model2.AddSetCommand.Execute(null);
            var extra = model2.Sets[1]; extra.Name = "Line"; extra.SourceProperty = "Grid2"; extra.Connection = PointConnectionMode.Lines; extra.Color = Colors.Orange;
            model2.AddSetCommand.Execute(null);
            var plane = model2.Sets[2]; plane.Name = "Plane"; plane.DirectJson = "[[0,0],[1,0],[1,1],[0,1]]"; plane.Connection = PointConnectionMode.Plane;
            Pump();
            Check(model2.Sets.Count == 3 && extra.Points.Count == 2 && plane.Points.Count == 4, "multiple point sets render independent sources and connections");
            Check(Descendants(details).OfType<Button>().Count(item => Equals(item.Content, "Remove") && item.DataContext is PointSetViewModel) == 3, "each point set has a remove action");
            variables.Set("CameraZoom", 1.25); variables.Set("ViewX", 4d); variables.Set("ViewY", -2d); variables.Set("CameraYaw", 75d);
            model3.Bindings[nameof(PointViewerViewModel.Zoom)].PropertyName = "CameraZoom";
            model3.Bindings[nameof(PointViewerViewModel.ViewX)].PropertyName = "ViewX";
            model3.Bindings[nameof(PointViewerViewModel.ViewY)].PropertyName = "ViewY";
            model3.Bindings[nameof(PointViewerViewModel.Yaw)].PropertyName = "CameraYaw";
            Pump(); Check(model3.EffectiveZoom == 1.25 && model3.EffectiveViewX == 4 && model3.EffectiveViewY == -2 && model3.EffectiveYaw == 75, "camera and rotation bindings resolve");
            variables.Set("CameraZoom", 2d); variables.Set("ViewX", 8d); variables.Set("CameraYaw", -15d); Pump();
            Check(model3.EffectiveZoom == 2 && model3.EffectiveViewX == 8 && model3.EffectiveYaw == -15, "camera and rotation bindings update live");
            model3.Bindings[nameof(PointViewerViewModel.Zoom)].PropertyName = "";
            model3.Bindings[nameof(PointViewerViewModel.ViewX)].PropertyName = "";
            model3.Bindings[nameof(PointViewerViewModel.ViewY)].PropertyName = "";
            model3.Bindings[nameof(PointViewerViewModel.Yaw)].PropertyName = "";
            var zoom = plot3.Zoom;
            plot3.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, 120) { RoutedEvent = UIElement.MouseWheelEvent, Source = plot3 });
            Check(plot3.Zoom > zoom, "wheel zooms direct 3D camera");
            plot3.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseDownEvent, Source = plot3, });
            plot3.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseMoveEvent, Source = plot3 });
            plot3.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseUpEvent, Source = plot3 });
            plot2.Fit(); Check(plot2.Zoom > 0 && double.IsFinite(plot2.Zoom), "fit applies a valid centered 2D scale");
            plot2.Reset(); Check(plot2.Zoom == 1, "reset restores 2D zoom");
            plot3.Fit(); Check(plot3.Zoom > 0 && double.IsFinite(plot3.Yaw) && double.IsFinite(plot3.Pitch), "3D fit has a finite camera");
            Check(Descendants(details).OfType<ComboBox>().Any(item => item.DataContext is PointSetViewModel set && set.SourceProperty == "Points2" && item.IsEditable), "details source selector is editable");
            var before = dirty;
            Task.Run(() => variables.Set("Points2", new ArrayValue("Vector2", [registry.ParseValue("Vector2", "{\"X\":8,\"Y\":9}")]))).GetAwaiter().GetResult(); Pump();
            Check(model2.Points.Single().X == 8 && dirty == before, "worker source update redraws without dirtying");
            variables.Set("Points2", new ArrayValue("Vector3", [v3])); Pump();
            Check(model2.Points.Count == 0 && model2.Status.Contains("Vector2"), "wrong source type clears points with status");
            variables.Set("Points2", twoArray); Pump();
            Check(model2.Points.Count == 2 && model2.Status == "", "restored source resumes");
            model2.SourceProperty = ""; model2.DirectJson = "bad"; Pump();
            Check(model2.Points.Count == 0 && model2.Status.Contains("JSON"), "invalid direct points report status");
            model2.DirectJson = "[[5,6]]"; Pump();
            Check(model2.Points.Single().Y == 6, "direct point JSON updates plot");
            model2.SourceProperty = "Grid2"; Pump();
            Check(model2.SourceProperty == "Grid2", "source selection remains after UI updates");
            var saved2 = model2.SaveDocumentData(); var saved3 = model3.SaveDocumentData();
            var restored2 = new Points2DViewModel(variables); restored2.LoadDocumentData(saved2);
            var restored3 = new Points3DViewModel(variables); restored3.LoadDocumentData(saved3);
            Check(restored2.SourceProperty == "Grid2" && restored3.SourceProperty == "Points3" && restored2.PointSize == 9 && !restored2.ShowAxes, "point viewers persist settings");
            Check(restored2.Sets.Count == 3 && restored2.Sets[1].Connection == PointConnectionMode.Lines && restored2.Sets[2].Connection == PointConnectionMode.Plane, "point sets, lines and planes persist");
            var copy = (Points2DViewModel)model2.Copy();
            Check(copy.SaveDocumentData().GetRawText() == saved2.GetRawText(), "point viewer copy persists");
            var disposable = new Points2DViewModel(variables); disposable.AddSetCommand.Execute(null); var disposableSet = disposable.Sets[1]; disposable.RemoveSetCommand.Execute(disposableSet);
            Check(disposable.Sets.Count == 1, "point sets can be removed while retaining one set");
            var invalid = JsonNode.Parse(saved2.GetRawText())!; invalid["Sets"]![0]!["DirectJson"] = "not-json"; invalid["Sets"]![0]!["SourceProperty"] = ""; using var invalidDocument = JsonDocument.Parse(invalid.ToJsonString());
            try { restored2.LoadDocumentData(invalidDocument.RootElement); throw new InvalidOperationException("invalid direct JSON accepted"); } catch (System.IO.InvalidDataException) { }
            var legacy = JsonNode.Parse(saved2.GetRawText())!; legacy["Sets"] = null; legacy["SourceProperty"] = "Grid2"; legacy["DirectJson"] = "[]"; legacy["PointSize"] = 8; legacy["PointColor"] = "#FF00FFFF"; using var legacyDocument = JsonDocument.Parse(legacy.ToJsonString());
            restored2.LoadDocumentData(legacyDocument.RootElement); Check(restored2.Sets.Count == 1 && restored2.SourceProperty == "Grid2" && restored2.PointSize == 8, "legacy single-set document migrates");
            Pump(); Check(model2.SourceProperty == "Grid2", "source remains selected after document checks");
            Check(model2.GetPropertyReferences().Count(item => item.PropertyName == "Grid2") >= 2, "multiple set references are reported");
            model2.OnDocumentItemDetached(); var points = model2.Points.Count; variables.Set("Grid2", new MatrixValue(1, 2, [10, 20])); Pump();
            Check(model2.Points.Count == points, "detached viewer ignores live changes");
            model2.OnDocumentItemReattached(); Pump(); Check(model2.Points.Count > 0 && model2.Points[0].X == 10, $"reattached viewer applies latest source: count={model2.Points.Count}, status={model2.Status}, source={model2.SourceProperty}, first={model2.Points.FirstOrDefault()}");
        }
        finally { model2.OnDocumentItemDetached(); model3.OnDocumentItemDetached(); window.Close(); }
    }

    private static void CheckPointCloudDepth()
    {
        var model = new Points3DViewModel(new VariableHandler()) { ShowAxes = false, Yaw = 0, Pitch = 0 };
        model.Sets[0].DirectJson = "[[0,0,1]]";
        model.Sets[0].Color = Colors.Red;
        model.Sets[0].PointSize = 30;
        model.AddSetCommand.Execute(null);
        model.Sets[1].DirectJson = "[[0,0,-1]]";
        model.Sets[1].Color = Colors.Blue;
        model.Sets[1].PointSize = 30;
        var plot = new PointPlot { Model = model, Width = 200, Height = 200 };
        plot.Measure(new Size(200, 200));
        plot.Arrange(new Rect(0, 0, 200, 200));

        Color CenterPixel()
        {
            var image = new RenderTargetBitmap(200, 200, 96, 96, PixelFormats.Pbgra32);
            image.Render(plot);
            var pixel = new byte[4];
            image.CopyPixels(new Int32Rect(100, 100, 1, 1), pixel, 4, 0);
            return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
        }

        Check(CenterPixel() == Colors.Red, "nearer red point covers the blue point in another set");
        model.Yaw = 180;
        Pump();
        Check(CenterPixel() == Colors.Blue, "rotating reverses point depth across sets");
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    { for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) { var child = VisualTreeHelper.GetChild(root, i); yield return child; foreach (var nested in Descendants(child)) yield return nested; } }
    private static void Pump() { var frame = new DispatcherFrame(); var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) }; timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; }; timer.Start(); Dispatcher.PushFrame(frame); }
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
