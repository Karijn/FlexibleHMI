using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using VariabeleManager;
using VariabeleManager.UI;

internal static class BrushVariableChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        var model = new VariabeleManagerViewModel(variables, registry);
        var view = new VariabeleManagerView { DataContext = model };
        var window = new Window { Content = view, Width = 1100, Height = 900, ShowInTaskbar = false };
        window.Show();
        try
        {
            model.PropertyName = "Gradient";
            model.SelectedType = "Brush";
            model.BrushEditor.Kind = "Linear";
            Pump();
            Check(model.BrushEditor.Stops.Count == 2, "new gradient has two stops");
            var directionInput = (TextBox)view.FindName("GradientDirection");
            var directionButton = (Button)view.FindName("ApplyGradientDirection");
            Check(directionInput.IsVisible && directionButton.Command is not null && directionInput.Text == "0", "direction editor is available for linear gradients");
            directionInput.Text = "90";
            directionButton.Command!.Execute(null); Pump();
            Check(model.BrushEditor.Preview is LinearGradientBrush directed && Math.Abs(directed.StartPoint.X - 0.5) < 1e-12 && Math.Abs(directed.StartPoint.Y) < 1e-12 && Math.Abs(directed.EndPoint.X - 0.5) < 1e-12 && Math.Abs(directed.EndPoint.Y - 1) < 1e-12, "90 degrees rotates endpoints and preview around midpoint");
            directionInput.Text = "invalid"; directionButton.Command.Execute(null);
            Check(model.BrushEditor.DirectionError.Contains("finite"), "invalid angle reports error");
            model.SavePropertyCommand.Execute(null);
            Check(!variables.GetVariableNames().Contains("Gradient") && model.ErrorMessage.Contains("direction"), "failed direction blocks saving");
            model.BrushEditor.StartX = "5"; model.BrushEditor.StartY = "5"; model.BrushEditor.EndX = "5"; model.BrushEditor.EndY = "5";
            directionInput.Text = "45"; directionButton.Command.Execute(null);
            Check(model.BrushEditor.DirectionError.Contains("differ"), "coincident endpoints cannot be rotated");
            model.BrushEditor.StartX = "0"; model.BrushEditor.StartY = "50"; model.BrushEditor.EndX = "100"; model.BrushEditor.EndY = "50";
            Check(model.BrushEditor.Direction == "0", "editing coordinates refreshes direction");
            foreach (var invalid in new[] { "-1", "361", "NaN", "Infinity", "" })
            {
                directionInput.Text = invalid;
                model.SavePropertyCommand.Execute(null);
                Check(model.BrushEditor.DirectionError.Contains("0 and 360") && !variables.GetVariableNames().Contains("Gradient"), "out-of-range direction blocks saving before apply");
                directionButton.Command.Execute(null);
                Check(model.BrushEditor.DirectionError.Contains("0 and 360"), "out-of-range direction rejected on apply");
            }
            foreach (var valid in new[] { "0", "360", "90" })
            {
                directionInput.Text = valid; directionButton.Command.Execute(null);
                Check(model.BrushEditor.DirectionError.Length == 0, "boundary and intermediate directions accepted");
            }
            Check(model.BrushEditor.Preview is LinearGradientBrush boundaryPreview && Math.Abs(boundaryPreview.EndPoint.Y - 1) < 1e-12, "valid angle renders after invalid input");
            model.BrushEditor.StartX = "0"; model.BrushEditor.StartY = "50"; model.BrushEditor.EndX = "100"; model.BrushEditor.EndY = "50";
            var add = Descendants(view).OfType<Button>().Single(button => Equals(button.Content, "Add stop"));
            Check(add.IsVisible && add.Command is not null, "gradient editor and add command are visible");
            add.Command!.Execute(null); Pump();
            var remove = Descendants(view).OfType<Button>().First(button => Equals(button.Content, "Remove") && button.DataContext is BrushStopViewModel);
            Check(remove.Command is not null, "gradient remove command resolves in template");
            remove.Command!.Execute(remove.CommandParameter); Pump();
            Check(model.BrushEditor.Stops.Count == 2, "remove command removes a stop");
            model.BrushEditor.Stops[0].Color = Colors.Red;
            model.BrushEditor.Stops[0].Offset = "invalid";
            model.SavePropertyCommand.Execute(null);
            Check(!variables.GetVariableNames().Contains("Gradient") && model.ErrorMessage.Contains("offset"), "invalid offset prevents saving");
            model.BrushEditor.Stops[0].Offset = 0.25.ToString(System.Globalization.CultureInfo.CurrentCulture);
            model.BrushEditor.Stops[1].Color = Colors.Blue;
            var startX = (TextBox)view.FindName("GradientStartX");
            Check(startX.IsVisible && !((StackPanel)view.FindName("RadialGeometry")).IsVisible, "linear coordinate controls are visible");
            startX.Text = "25";
            model.BrushEditor.StartY = "75"; model.BrushEditor.EndX = "80"; model.BrushEditor.EndY = "20";
            Check(model.BrushEditor.Preview is LinearGradientBrush preview && preview.StartPoint == new Point(0.25, 0.75) && preview.EndPoint == new Point(0.8, 0.2), "relative coordinates update preview");
            model.BrushEditor.EndX = "NaN";
            model.SavePropertyCommand.Execute(null);
            Check(!variables.GetVariableNames().Contains("Gradient") && model.ErrorMessage.Contains("positions"), "invalid position prevents saving");
            model.BrushEditor.EndX = "80";
            model.SavePropertyCommand.Execute(null);
            var original = variables.Get<Brush>("Gradient") as LinearGradientBrush;
            Check(original is { IsFrozen: true } && original.GradientStops[0].Color == Colors.Red && original.GradientStops[0].Offset == 0.25 && original.GradientStops[1].Color == Colors.Blue && original.StartPoint == new Point(0.25, 0.75) && original.EndPoint == new Point(0.8, 0.2), "linear brush saved with stops and positions");
            Check(model.Properties.Single(row => row.Name == "Gradient").Type == "Brush", "change notification adds brush row");
            model.SelectedProperty = model.Properties.Single(row => row.Name == "Gradient");
            model.BrushEditor.Stops[0].Color = Colors.Green;
            Check(original!.GradientStops[0].Color == Colors.Red, "editing does not mutate stored brush");
            model.NewPropertyCommand.Execute(null);

            var radial = new RadialGradientBrush { Center = new Point(0.2, 0.3), GradientOrigin = new Point(0.4, 0.1), RadiusX = 0.7, RadiusY = 0.8, Opacity = 0.6, SpreadMethod = GradientSpreadMethod.Reflect, MappingMode = BrushMappingMode.Absolute, Transform = new TranslateTransform(2, 3) };
            radial.GradientStops.Add(new GradientStop(Colors.Gold, 0));
            radial.GradientStops.Add(new GradientStop(Color.FromArgb(100, 1, 2, 3), 1));
            variables.Set("Radial", radial);
            variables.Set("Solid", new SolidColorBrush(Colors.Purple) { Opacity = 0.4 });
            var document = new VariableHandlerDocumentProperties(variables, registry);
            var snapshot = document.GetVariabeles();
            var restored = new VariableHandler();
            var restoredRegistry = new StructTypeRegistry(restored);
            var restoredDocument = new VariableHandlerDocumentProperties(restored, restoredRegistry);
            restoredDocument.LoadVariabeles(snapshot);
            var savedRadial = (RadialGradientBrush)restored.Get<Brush>("Radial");
            Check(savedRadial.IsFrozen && savedRadial.Center == radial.Center && savedRadial.GradientOrigin == radial.GradientOrigin && savedRadial.RadiusX == radial.RadiusX && savedRadial.RadiusY == radial.RadiusY && savedRadial.Opacity == radial.Opacity && savedRadial.SpreadMethod == radial.SpreadMethod && savedRadial.MappingMode == radial.MappingMode && savedRadial.Transform.Value == radial.Transform.Value && savedRadial.GradientStops[1].Color == radial.GradientStops[1].Color, "radial brush round trips");
            Check(restored.Get<Brush>("Gradient") is LinearGradientBrush savedLinear && savedLinear.GradientStops[0].Color == Colors.Red && savedLinear.GradientStops[0].Offset == 0.25 && savedLinear.StartPoint == new Point(0.25, 0.75) && savedLinear.EndPoint == new Point(0.8, 0.2), "linear brush and positions round trip");
            Check(restored.Get<Brush>("Solid") is SolidColorBrush savedSolid && savedSolid.Color == Colors.Purple && savedSolid.Opacity == 0.4, "solid brush round trips");
            var restoredModel = new VariabeleManagerViewModel(restored, restoredRegistry);
            Check(restoredModel.Properties.Count(row => row.Type == "Brush") == 3, "loaded brush rows appear");
            restoredModel.SelectedProperty = restoredModel.Properties.Single(row => row.Name == "Radial");
            Check(restoredModel.BrushEditor.CoordinateMode == "Absolute (DIP)" && restoredModel.BrushEditor.CenterX == 0.2.ToString("R", System.Globalization.CultureInfo.CurrentCulture), "absolute coordinates loaded");
            restoredModel.SavePropertyCommand.Execute(null);
            Check(restored.Get<Brush>("Radial") is RadialGradientBrush edited && edited.Center == radial.Center && edited.Transform.Value == radial.Transform.Value, "editing preserves gradient geometry and transform");
            restoredModel.SelectedProperty = restoredModel.Properties.Single(row => row.Name == "Radial");
            restoredModel.BrushEditor.RadiusX = "-1";
            restoredModel.SavePropertyCommand.Execute(null);
            Check(restoredModel.ErrorMessage.Contains("radii"), "negative radius is rejected");
            restoredModel.BrushEditor.CoordinateMode = "Relative (%)";
            restoredModel.BrushEditor.CenterX = "25"; restoredModel.BrushEditor.CenterY = "75";
            restoredModel.BrushEditor.OriginX = "10"; restoredModel.BrushEditor.OriginY = "20";
            restoredModel.BrushEditor.RadiusX = "50"; restoredModel.BrushEditor.RadiusY = "100";
            restoredModel.SavePropertyCommand.Execute(null);
            Check(restored.Get<Brush>("Radial") is RadialGradientBrush relative && relative.MappingMode == BrushMappingMode.RelativeToBoundingBox && relative.Center == new Point(0.25, 0.75) && relative.GradientOrigin == new Point(0.1, 0.2) && relative.RadiusX == 0.5 && relative.RadiusY == 1, "radial percentage geometry saved");
            restoredModel.SelectedProperty = restoredModel.Properties.Single(row => row.Name == "Gradient");
            Check(restoredModel.BrushEditor.StartX == "25" && restoredModel.BrushEditor.EndX == "80", "relative positions loaded as percentages");
            restoredModel.BrushEditor.CoordinateMode = "Absolute (DIP)";
            restoredModel.SavePropertyCommand.Execute(null);
            Check(restored.Get<Brush>("Gradient") is LinearGradientBrush absolute && absolute.MappingMode == BrushMappingMode.Absolute && absolute.StartPoint == new Point(25, 75) && absolute.EndPoint == new Point(80, 20), "absolute positions saved without percent scaling");
            var positionsSnapshot = restoredDocument.GetVariabeles();
            var again = new VariableHandler();
            new VariableHandlerDocumentProperties(again, new StructTypeRegistry(again)).LoadVariabeles(positionsSnapshot);
            Check(again.Get<Brush>("Gradient") is LinearGradientBrush roundTrip && roundTrip.MappingMode == BrushMappingMode.Absolute && roundTrip.StartPoint == new Point(25, 75) && roundTrip.EndPoint == new Point(80, 20), "absolute linear geometry persists");
            Check(again.Get<Brush>("Radial") is RadialGradientBrush radialRoundTrip && radialRoundTrip.Center == new Point(0.25, 0.75) && radialRoundTrip.GradientOrigin == new Point(0.1, 0.2) && radialRoundTrip.RadiusY == 1, "relative radial geometry persists");
            restoredModel.SelectedProperty = restoredModel.Properties.Single(row => row.Name == "Gradient");
            restoredModel.BrushEditor.Direction = "180"; restoredModel.BrushEditor.ApplyDirectionCommand.Execute(null);
            var rotated = (LinearGradientBrush)restoredModel.BrushEditor.Preview!;
            Check(rotated.MappingMode == BrushMappingMode.Absolute && rotated.StartPoint.X > rotated.EndPoint.X && Math.Abs(rotated.StartPoint.Y - rotated.EndPoint.Y) < 1e-10, "absolute direction points left");
            restoredModel.SavePropertyCommand.Execute(null);
            var rotatedSnapshot = restoredDocument.GetVariabeles();
            var finalStore = new VariableHandler();
            new VariableHandlerDocumentProperties(finalStore, new StructTypeRegistry(finalStore)).LoadVariabeles(rotatedSnapshot);
            var finalBrush = (LinearGradientBrush)finalStore.Get<Brush>("Gradient");
            Check(finalBrush.StartPoint == rotated.StartPoint && finalBrush.EndPoint == rotated.EndPoint, "rotated direction survives document save and load");
            var previousCulture = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("nl-NL");
                var precise = new LinearGradientBrush { StartPoint = new Point(0.12345678901234567, 0.7), EndPoint = new Point(0.9, 0.3) };
                var editor = new BrushEditorViewModel(); editor.Load(precise);
                Check(editor.TryCreateBrush(out var unchanged, out _) && unchanged is LinearGradientBrush unchangedLinear && unchangedLinear.StartPoint == precise.StartPoint && unchangedLinear.EndPoint == precise.EndPoint, "unchanged relative coordinates retain precision");
                editor.StartX = "12,5";
                Check(editor.TryCreateBrush(out var localized, out _) && localized is LinearGradientBrush localizedLinear && localizedLinear.StartPoint.X == 0.125, "coordinates use current culture");
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = previousCulture; }
            restored.Set("Empty", new LinearGradientBrush());
            restoredModel.SelectedProperty = restoredModel.Properties.Single(row => row.Name == "Empty");
            restoredModel.SavePropertyCommand.Execute(null);
            Check(restored.Get<Brush>("Empty") is LinearGradientBrush empty && empty.GradientStops.Count == 0, "empty gradients remain empty when edited");
            restoredModel.OnDocumentItemDetached();
            try
            {
                restoredDocument.LoadVariabeles([new TreeDocumentVariabele("Bad", "Brush", "{bad json")]);
                throw new Exception("invalid brush accepted");
            }
            catch (InvalidDataException) { }
            Check(restored.Get<Brush>("Radial") is RadialGradientBrush, "invalid document leaves existing variables intact");
        }
        finally { model.OnDocumentItemDetached(); window.Close(); }
    }
}
