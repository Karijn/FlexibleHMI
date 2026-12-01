using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Controls.Interfaces;
using Controls.UI;
using PropertyManager;
using PropertyManager.UI;

internal static class PropertyManagerPlacementChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var model = new BaseControlViewModel(variables);
        model.OnDocumentItemReattached();
        variables.Set("caption", "Hello");
        variables.Set("customPlacement", "Below right");
        var editor = new PropertyManagerViewModel(variables, new StructTypeRegistry(variables));
        var view = new PropertyManagerView { DataContext = editor };
        var window = new Window { Content = view, Width = 1000, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            var placement = (ComboBox)view.FindName("PlacementEditor");
            var font = (ComboBox)view.FindName("FontEditor");
            var text = (TextBox)view.FindName("ValueEditor");
            editor.SelectedProperty = editor.Properties.Single(row => row.Name == "Global_TitlePlacement");
            Pump();
            Check(placement.IsVisible && !text.IsVisible && !font.IsVisible && placement.IsEditable, "title placement uses the placement editor");
            Check(placement.Items.Cast<string>().SequenceEqual(Enum.GetNames<CaptionPlacement>()) && placement.Text == "AboveLeft", "all supported placements and current value are shown");
            placement.SelectedItem = nameof(CaptionPlacement.BelowRight);
            Pump();
            Check(editor.ValueInput == "BelowRight", "selection updates the string value");
            editor.SavePropertyCommand.Execute(null);
            Pump();
            Check(variables.TryGet<string>("Global_TitlePlacement", out var saved) && saved == "BelowRight" && Equals(model.Bindings["TitlePlacement"].Effective, CaptionPlacement.BelowRight), "saving updates the bound control");
            editor.SelectedProperty = editor.Properties.Single(row => row.Name == "Global_SubTitlePlacement");
            Pump();
            Check(placement.IsVisible && placement.Text == "AboveLeft", "subtitle placement uses the editor");
            editor.SelectedProperty = editor.Properties.Single(row => row.Name == "customPlacement");
            Pump();
            Check(placement.IsVisible && placement.Text == "Below right" && editor.ValueInput == "Below right", "existing noncanonical strings are preserved");
            editor.UseFontEditor = true;
            Pump();
            Check(font.IsVisible && !placement.IsVisible && editor.ValueInput == "Below right", "switching to font editor preserves value");
            editor.UsePlacementEditor = true;
            Pump();
            Check(placement.IsVisible && !font.IsVisible && !editor.UseFontEditor && editor.ValueInput == "Below right", "switching to placement editor preserves value");
            editor.UsePlacementEditor = false;
            Pump();
            Check(text.IsVisible && editor.ValueInput == "Below right", "turning off placement editing preserves value");
            editor.SelectedProperty = editor.Properties.Single(row => row.Name == "caption");
            Pump();
            Check(text.IsVisible && !placement.IsVisible && editor.ValueInput == "Hello", "ordinary strings keep the text editor");
            editor.UsePlacementEditor = true;
            Pump();
            Check(placement.IsVisible && editor.ValueInput == "Hello", "placement editor can be selected for another string");
            editor.SelectedType = "Boolean";
            Pump();
            Check(!placement.IsVisible && !text.IsVisible && !font.IsVisible, "other types retain their own editors");
        }
        finally { editor.OnDocumentItemDetached(); model.OnDocumentItemDetached(); window.Close(); }
    }
}
