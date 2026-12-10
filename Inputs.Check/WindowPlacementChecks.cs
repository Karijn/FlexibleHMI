using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.Templates;
using FlexibleHMI.ViewModels;
using FlexibleHMI.Views;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager;

internal static class WindowPlacementChecks
{
    public class SettingsProxy : DispatchProxy
    {
        public double Width = 800, Height = 450, Zoom = 1;
        public bool Maximized, FullScreen, Fit;
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
        {
            "get_WindowWidth" => Width,
            "get_WindowHeight" => Height,
            "get_IsWindowMaximized" => Maximized,
            "get_IsPresentationFullScreen" => FullScreen,
            "get_DocumentZoom" => Zoom,
            "get_ZoomToFit" => Fit,
            "get_RecentFiles" => Array.Empty<string>(),
            "SaveWindowPlacement" => Save(args!),
            _ => method.ReturnType == typeof(void) ? null : method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null
        };
        private object? Save(object?[] args)
        {
            Width = (double)args[0]!; Height = (double)args[1]!;
            Maximized = (bool)args[2]!; FullScreen = (bool)args[3]!;
            Zoom = (double)args[4]!; Fit = (bool)args[5]!;
            return null;
        }
    }

    public class ConfirmationProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
        {
            "ConfirmSaveChanges" => UnsavedChangesDecision.Discard,
            "Confirm" => true,
            _ => method.ReturnType == typeof(void) ? null : method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null
        };
    }

    private sealed class Manager(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => -1;
        public override string ChildRule => "Children";
        public override TreeItemNode Copy() => Copy(new Manager(kind));
    }

    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
    private static bool Near(double a, double b) => Math.Abs(a - b) < 1;

    public static void Run()
    {
        var path = Path.Combine(Path.GetTempPath(), "FlexibleHMI-window-check-" + Guid.NewGuid() + ".json");
        try
        {
            UserSettingsService OpenSettings() => (UserSettingsService)Activator.CreateInstance(typeof(UserSettingsService), BindingFlags.Instance | BindingFlags.NonPublic, null, [path], null)!;
            File.WriteAllText(path, "{\"WindowWidth\": 850, \"WindowHeight\": 650}");
            var stored = OpenSettings();
            Check(stored.WindowWidth == 850 && stored.WindowHeight == 650 && !stored.IsWindowMaximized && !stored.IsPresentationFullScreen && stored.DocumentZoom == 1 && !stored.ZoomToFit, "legacy settings retain dimensions and default window and zoom states");
            stored.SaveWindowPlacement(920, 680, true, true, 2.5, true);
            stored = OpenSettings();
            Check(stored.WindowWidth == 920 && stored.WindowHeight == 680 && stored.IsWindowMaximized && stored.IsPresentationFullScreen && stored.DocumentZoom == 2.5 && stored.ZoomToFit, "window placement and zoom persist to disk");
            stored.SaveWindowPlacement(810, 610, false, false, 0.5, false);
            stored = OpenSettings();
            Check(stored.WindowWidth == 810 && stored.WindowHeight == 610 && !stored.IsWindowMaximized && !stored.IsPresentationFullScreen && stored.DocumentZoom == 0.5 && !stored.ZoomToFit, "normal mode overwrites previous states");
            File.WriteAllText(path, "{\"DocumentZoom\": 99, \"ZoomToFit\": true}");
            stored = OpenSettings();
            Check(stored.DocumentZoom == 1 && stored.ZoomToFit, "invalid saved zoom falls back without changing fit mode");
        }
        finally { if (File.Exists(path)) File.Delete(path); }

        var services = new ServiceCollection();
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        foreach (var kind in kinds) services.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Manager((string)key!));
        using var provider = services.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var settings = DispatchProxy.Create<IUserSettingsService, SettingsProxy>();
        var state = (SettingsProxy)(object)settings;
        var variables = new VariableHandler();
        MainWindow NewWindow()
        {
            var model = new MainWindowViewModel(DispatchProxy.Create<IConfirmationService, ConfirmationProxy>(),
                DispatchProxy.Create<IThemeService, DocumentSizeViewChecks.Fake<IThemeService>>(), DispatchProxy.Create<ITreeDocumentService, DocumentSizeViewChecks.Fake<ITreeDocumentService>>(),
                new EmptyTreeDocumentVariabeles(), settings, creators, variables: variables);
            var selector = new ViewTemplateSelector(ViewKind.MainView, [], new DataTemplate());
            return new MainWindow(model, settings, selector, selector, variables) { ShowInTaskbar = false };
        }
        void Toggle(MainWindow window) => typeof(MainWindow).GetMethod("TogglePresentation", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, null);
        var window = NewWindow(); window.Show(); Pump();
        window.Width = 750; window.Height = 600; Pump(); window.Close();
        Check(Near(state.Width, 750) && Near(state.Height, 600) && !state.Maximized && !state.FullScreen, "normal dimensions saved on close");
        window = NewWindow(); window.Show(); Pump();
        Check(Near(window.ActualWidth, state.Width) && Near(window.ActualHeight, state.Height), "normal dimensions restored on startup");
        window.WindowState = WindowState.Maximized; Pump(); Toggle(window); Pump(); window.Close();
        Check(Near(state.Width, 750) && Near(state.Height, 600) && state.Maximized && state.FullScreen, "fullscreen preserves maximized state and normal bounds");
        window = NewWindow(); window.Show(); Pump();
        Check(window.WindowStyle == WindowStyle.None && !((MainWindowViewModel)window.DataContext).IsEditMode, "fullscreen restored at startup");
        Toggle(window); Pump();
        Check(window.WindowState == WindowState.Maximized && Near(window.RestoreBounds.Width, 750) && Near(window.RestoreBounds.Height, 600), "exiting restored fullscreen returns to maximized with normal bounds");
        window.WindowState = WindowState.Minimized; Pump(); window.Close();
        Check(state.Maximized && !state.FullScreen && Near(state.Width, 750) && Near(state.Height, 600), "closing minimized preserves prior maximized state and bounds");
        window = NewWindow(); window.Show(); Pump();
        Check(window.WindowState == WindowState.Maximized && window.WindowStyle != WindowStyle.None, "maximized non-fullscreen state restored");
        window.WindowState = WindowState.Normal; Pump(); window.Close();
        Check(!state.Maximized && !state.FullScreen, "restoring then closing clears maximized state");
        window = NewWindow(); window.Show(); Pump(); Toggle(window); Pump(); window.Close();
        Check(state.FullScreen && !state.Maximized && Near(state.Width, 750) && Near(state.Height, 600), "fullscreen preserves normal window dimensions");
        window = NewWindow(); window.Show(); Pump(); Toggle(window); Pump();
        Check(window.WindowState == WindowState.Normal && window.WindowStyle != WindowStyle.None && Near(window.ActualWidth, 750) && Near(window.ActualHeight, 600), "exiting restored fullscreen returns to normal dimensions");
        window.Close();
        Check(!state.FullScreen && !state.Maximized, "exiting fullscreen is saved on close");

        window = NewWindow(); window.Show(); Pump();
        var slider = (Slider)window.FindName("DocumentZoom");
        var fit = (CheckBox)window.FindName("ZoomToFit");
        slider.Value = 2.25; Pump(); window.Close();
        Check(state.Zoom == 2.25 && !state.Fit, "manual zoom saved on close");
        window = NewWindow(); window.Show(); Pump();
        slider = (Slider)window.FindName("DocumentZoom"); fit = (CheckBox)window.FindName("ZoomToFit");
        Check(slider.Value == 2.25 && fit.IsChecked == false, "manual zoom restored on startup");
        fit.IsChecked = true; Pump(); Toggle(window); Pump(); window.Close();
        Check(state.Zoom == 2.25 && state.Fit && state.FullScreen, "fit and fullscreen save retained manual zoom instead of fitted scale");
        window = NewWindow(); window.Show(); Pump();
        slider = (Slider)window.FindName("DocumentZoom"); fit = (CheckBox)window.FindName("ZoomToFit");
        Check(fit.IsChecked == true && !slider.IsEnabled && window.WindowStyle == WindowStyle.None, "fit and fullscreen restored together");
        var model = (MainWindowViewModel)window.DataContext;
        model.DocumentSize.Width = 400; model.DocumentSize.Height = 300; Pump();
        var viewport = (ScrollViewer)window.FindName("DocumentViewport");
        var expectedFit = Math.Min(viewport.ViewportWidth / 400, viewport.ViewportHeight / 300);
        Check(Math.Abs(slider.Value - expectedFit) < 0.001, "restored fit responds to document size changes");
        Toggle(window); Pump(); fit.IsChecked = false; Pump();
        Check(slider.Value == 2.25 && slider.IsEnabled, "disabling restored fit returns to saved manual zoom");
        window.Close();
        Check(state.Zoom == 2.25 && !state.Fit, "disabling fit persists on close");
    }
}
