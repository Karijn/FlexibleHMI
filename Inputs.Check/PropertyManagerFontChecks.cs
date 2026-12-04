using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Controls.UI;
using VariabeleManager;
using VariabeleManager.UI;

internal static class PropertyManagerFontChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private sealed class EmptyProvider : IServiceProvider { public object? GetService(Type serviceType) => null; }

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var baseModel = new BaseControlViewModel(variables);
        baseModel.OnDocumentItemReattached();
        variables.Set("caption", "Hello");
        variables.Set("custom", "Unavailable Custom Font");
        var editor = new PropertyManagerViewModel(variables, new StructTypeRegistry(variables));
        var view = new PropertyManagerView { DataContext = editor };
        var window = new Window { Content = view, Width = 1000, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            var option = new PropertyManagerCreator(new EmptyProvider());
            Check(option.Name == "Variable Manager" && option.Kind == "propertymanager" && editor.Name == option.Name && editor.Kind == option.Kind, "manager display name changes but document kind remains compatible");
            Check(view.Content is Expander { Header: "Variable Manager" }, "manager view shows the new name");
            using (var document = System.Text.Json.JsonDocument.Parse("{\"IsExpanded\":false}")) editor.LoadDocumentData(document.RootElement);
            Check(!editor.IsExpanded && editor.SaveDocumentData().GetProperty("IsExpanded").GetBoolean() == false, "legacy manager settings still load and save");
            editor.IsExpanded = true;
            Pump();
            var fontEditor = (ComboBox)view.FindName("FontEditor");
            var valueEditor = (TextBox)view.FindName("ValueEditor");
            editor.SelectedProperty = editor.Properties.Single(row => row.Name == "Global_TitleFont");
            Pump();
            Check(fontEditor.IsVisible && !valueEditor.IsVisible && fontEditor.IsEditable && fontEditor.Items.Count > 1, "default title font uses installed-font editor");
            Check(fontEditor.Text == editor.ValueInput && variables.TryGet<string>("Global_TitleFont", out var original) && original == editor.ValueInput, "current font is preserved");
            var chosen = fontEditor.Items.Cast<string>().First(name => name != editor.ValueInput);
            fontEditor.SelectedItem = chosen;
            Pump();
            Check(editor.ValueInput == chosen, "selection updates the string value");
            editor.SavePropertyCommand.Execute(null);
            Pump();
            Check(variables.TryGet<string>("Global_TitleFont", out var saved) && saved == chosen && ((System.Windows.Media.FontFamily)baseModel.Bindings["TitleFont"].Effective).Source == chosen, "font saves as string and updates bound control");
            editor.SelectedProperty = editor.Properties.Single(row => row.Name == "Global_SubTitleFont");
            Pump();
            Check(fontEditor.IsVisible && fontEditor.Text == editor.ValueInput, "subtitle font uses the picker");
            editor.SelectedProperty = editor.Properties.Single(row => row.Name == "caption");
            Pump();
            Check(!fontEditor.IsVisible && valueEditor.IsVisible && editor.ValueInput == "Hello", "ordinary strings use the text editor");
            editor.SelectedProperty = editor.Properties.Single(row => row.Name == "custom");
            editor.UseFontEditor = true;
            Pump();
            Check(fontEditor.IsVisible && fontEditor.Text == "Unavailable Custom Font" && editor.ValueInput == "Unavailable Custom Font", "manual font editor preserves custom font names");
            editor.UseFontEditor = false;
            Pump();
            Check(valueEditor.IsVisible && editor.ValueInput == "Unavailable Custom Font", "switching editor preserves the value");
            editor.SelectedType = "Boolean";
            Pump();
            Check(!fontEditor.IsVisible && !valueEditor.IsVisible, "other types retain their own editors");
        }
        finally { editor.OnDocumentItemDetached(); baseModel.OnDocumentItemDetached(); window.Close(); }
    }
}
