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

internal static class DocumentSizeViewChecks
{
    public class Fake<T> : DispatchProxy where T : class
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == "get_RecentFiles") return Array.Empty<string>();
            if (method.Name == "Confirm") return true;
            if (method.ReturnType == typeof(void)) return null;
            return method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null;
        }
    }

    private sealed class Manager(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => -1;
        public override string ChildRule => "Children";
        public override TreeItemNode Copy() => Copy(new Manager(kind));
    }

    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    public static void Run()
    {
        var services = new ServiceCollection();
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        foreach (var kind in kinds) services.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Manager((string)key!));
        using var provider = services.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var settings = DispatchProxy.Create<IUserSettingsService, Fake<IUserSettingsService>>();
        var variables = new VariableHandler();
        var model = new MainWindowViewModel(DispatchProxy.Create<IConfirmationService, Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, Fake<IThemeService>>(), DispatchProxy.Create<ITreeDocumentService, Fake<ITreeDocumentService>>(),
            new EmptyTreeDocumentVariabeles(), settings, creators, variables: variables);
        model.DocumentSize.Width = 200; model.DocumentSize.Height = 100;
        var selector = new ViewTemplateSelector(ViewKind.MainView, [], new DataTemplate());
        var window = new MainWindow(model, settings, selector, selector, variables) { Width = 900, Height = 700, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var document = (ItemsControl)window.FindName("MainDocument");
            var border = (Border)VisualTreeHelper.GetParent(document);
            var zoom = (Slider)window.FindName("DocumentZoom");
            Check(border.Width == 200 && border.Height == 100 && border.ClipToBounds, "document dimensions and clipping");
            var tabs = (TabControl)window.FindName("DocumentTabs");
            Check(tabs.Items.Count > 1 && ((TabItem)tabs.Items[1]).Header.Equals("Document properties"), "document properties is second tab");
            zoom.Value = 2; Pump();
            Check(border.LayoutTransform is ScaleTransform { ScaleX: 2, ScaleY: 2 } && border.Width == 200, "zoom scales without changing dimensions");
            variables.Set("width", 320);
            model.DocumentSize.WidthSource = "width"; Pump();
            Check(border.Width == 320, "variable resizes displayed document");
            using var searchProvider = new ServiceCollection().AddSingleton(model).BuildServiceProvider();
            var search = new VariabeleUsageSearch(searchProvider);
            var usage = search.FindUsages("width").Single();
            Check(usage.Location == "Width" && search.TrySelectUsage(usage), "document variable usage is searchable");
            Pump();
            Check(tabs.SelectedIndex == 1, "document usage opens properties tab");
            tabs.SelectedIndex = 0; Pump();
            var fit = (CheckBox)window.FindName("ZoomToFit");
            var viewport = (ScrollViewer)window.FindName("DocumentViewport");
            var scale = (ScaleTransform)border.LayoutTransform;
            fit.IsChecked = true; Pump();
            void CheckFit()
            {
                double expected = Math.Min(viewport.ViewportWidth / model.DocumentSize.EffectiveWidth, viewport.ViewportHeight / model.DocumentSize.EffectiveHeight);
                Check(Math.Abs(scale.ScaleX - expected) < 0.001 && Math.Abs(scale.ScaleY - expected) < 0.001, $"fit zoom: expected {expected}, got {scale.ScaleX}");
                Check(Math.Abs(zoom.Value - expected) < 0.001, $"slider follows fit: expected {expected}, got {zoom.Value}");
                Check(!zoom.IsEnabled, "manual slider disabled while fitting");
            }
            CheckFit();
            model.DocumentSize.Height = 10000; Pump(); CheckFit();
            Check(scale.ScaleX < 0.1 && zoom.Minimum == scale.ScaleX, "fit and slider extend below the manual range");
            model.DocumentSize.Height = 10; variables.Set("width", 10); Pump(); CheckFit();
            Check(scale.ScaleX > 4 && zoom.Maximum == scale.ScaleX, "fit and slider extend above the manual range");
            model.DocumentSize.Height = 100; Pump();
            variables.Set("width", 2400); Pump(); CheckFit();
            window.Width = 750; window.Height = 600; Pump(); CheckFit();
            fit.IsChecked = false; Pump();
            Check(zoom.IsEnabled && scale.ScaleX == 2 && zoom.Value == 2 && zoom.Minimum == 0.1 && zoom.Maximum == 4, "manual zoom and range restored after fit");
            fit.IsChecked = true; Pump();
            tabs.SelectedIndex = 1; Pump();
            var menu = (MenuItem)window.FindName("FullScreenMenuItem");
            Check(menu.InputGestureText == "Ctrl+E", "fullscreen menu displays shortcut");
            var before = new Size(window.ActualWidth, window.ActualHeight);
            menu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            var host = (ContentControl)window.FindName("FullScreenHost");
            Check(window.WindowStyle == WindowStyle.None && !model.IsEditMode && host.Visibility == Visibility.Visible && ReferenceEquals(host.Content, window.FindName("DocumentPanel")), "full screen displays only the document");
            Check(((FrameworkElement)window.FindName("ZoomToolbar")).Visibility == Visibility.Collapsed && ((FrameworkElement)window.FindName("WindowLayout")).Margin == new Thickness(0), "presentation hides zoom toolbar and outer margins");
            CheckFit();
            variables.Set("width", 1600); Pump(); CheckFit();
            Check(border.Width == 1600, "document bindings remain live in full screen");
            model.IsMainContentFullScreen = true;
            typeof(MainWindow).GetMethod("TogglePresentation", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, null); Pump();
            Check(window.WindowStyle != WindowStyle.None && model.IsEditMode && !model.IsMainContentFullScreen && host.Visibility == Visibility.Collapsed && tabs.SelectedIndex == 1, "restore returns to editing and prior tab");
            Check(Math.Abs(window.ActualWidth - before.Width) < 1 && Math.Abs(window.ActualHeight - before.Height) < 1, "restore returns the original window size");
            window.WindowState = WindowState.Maximized; Pump();
            var restoreBounds = window.RestoreBounds;
            typeof(MainWindow).GetMethod("TogglePresentation", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, null); Pump();
            Check(window.WindowStyle == WindowStyle.None && !model.IsEditMode, "shortcut toggle enters presentation");
            typeof(MainWindow).GetMethod("TogglePresentation", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, null); Pump();
            Check(window.WindowState == WindowState.Maximized && Math.Abs(window.RestoreBounds.Width - restoreBounds.Width) < 1 && Math.Abs(window.RestoreBounds.Height - restoreBounds.Height) < 1, "maximized state and normal bounds restored");
        }
        finally { window.Close(); }
    }
}
