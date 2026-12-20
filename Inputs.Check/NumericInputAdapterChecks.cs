using System.Windows;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using Inputs.UI.Slider;
using VariabeleManager;

internal static class NumericInputAdapterChecks
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("integer", 4);
        var type = typeof(SliderView).Assembly.GetType("Inputs.UI.Slider.SliderViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        var lifetime = (IDocumentItemDetached)model;
        void Set(string name, object value) => type.GetProperty(name)!.SetValue(model, value);
        object? Get(string name) => type.GetProperty(name)!.GetValue(model);
        lifetime.OnDocumentItemReattached();
        var window = new Window { Content = new SliderView { DataContext = model }, Width = 400, Height = 200, ShowInTaskbar = false };
        window.Show();
        try
        {
            Set("PropertyName", "integer"); Pump();
            Check((bool)Get("IsAvailable")! && (double)Get("NumericValue")! == 4, "integer source resolves in slider");
            Set("NumericValue", 4.6d); Pump();
            Check(variables.Get<int>("integer") == 5, "slider retains integer rounding");
            variables.Set("integer", double.NaN); Pump();
            Check(!(bool)Get("IsAvailable")!, "nonfinite source is unavailable");
            variables.Set("integer", 7d); Pump();
            Check((bool)Get("IsAvailable")! && (double)Get("NumericValue")! == 7, "valid source recovers");
        }
        finally { window.Close(); lifetime.OnDocumentItemDetached(); }
    }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}
