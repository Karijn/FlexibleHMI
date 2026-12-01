using System.ComponentModel;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.Templates;
using FlexibleHMI.ViewModels;
using FlexibleHMI.Views;
using Microsoft.Extensions.DependencyInjection;

internal static class BaseControlTestWindowChecks
{
    private sealed class Node(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => -1;
        public override string ChildRule => "Children";
        public override TreeItemNode Copy() => Copy(new Node(kind));
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        var registrations = new ServiceCollection();
        foreach (var kind in kinds) registrations.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Node((string)key!));
        using var provider = registrations.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var settings = DispatchProxy.Create<IUserSettingsService, RightPanelChecks.SettingsFake>();
        var model = new MainWindowViewModel(
            DispatchProxy.Create<IConfirmationService, GridDragChecks.Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, GridDragChecks.Fake<IThemeService>>(),
            DispatchProxy.Create<ITreeDocumentService, GridDragChecks.Fake<ITreeDocumentService>>(),
            DispatchProxy.Create<ITreeDocumentProperties, GridDragChecks.Fake<ITreeDocumentProperties>>(), settings, creators);
        var selector = new ViewTemplateSelector(ViewKind.MainView, [], new DataTemplate());
        var main = new MainWindow(model, settings, selector, selector) { ShowInTaskbar = false };
        main.Show();
        try
        {
            Pump();
            var menu = (MenuItem)main.FindName("BaseControlTestMenuItem");
            bool opened = false;
            Exception? failure = null;
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                var dialog = Application.Current.Windows.OfType<BaseControlTestWindow>().SingleOrDefault();
                try
                {
                    Check(dialog != null && dialog.Owner == main && dialog.IsVisible, "menu opens owned test window");
                    var details = Descendants(dialog!).OfType<BaseControlDetails>().Single();
                    var preview = Descendants(dialog!).OfType<BaseControl>().Single();
                    var previewModel = (BaseControlViewModel)dialog!.DataContext;
                    Check(ReferenceEquals(details.DataContext, previewModel), "details uses preview model");
                    foreach (PropertyDescriptor property in TypeDescriptor.GetProperties(previewModel).Cast<PropertyDescriptor>().Where(p => p.ComponentType == typeof(BaseControlViewModel) && p.IsReadOnly == false))
                    {
                        var dp = DependencyPropertyDescriptor.FromName(property.Name, typeof(BaseControl), typeof(BaseControl))!.DependencyProperty;
                        Check(preview.GetBindingExpression(dp)?.ParentBinding.Path.Path == $"Bindings[{property.Name}].Effective", property.Name + " preview binding");
                    }
                    var editor = (TextBox)details.FindName("TitleEditor");
                    editor.Text = "Edited in test"; editor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump();
                    Check(previewModel.Title == "Edited in test" && preview.Title == "Edited in test", "editor updates live preview");
                    previewModel.HasError = true; previewModel.ErrorBorderColor = Colors.Orange; previewModel.ErrorBorderWidth = 5; Pump();
                    var border = (Border)preview.Template.FindName("ControlBorder", preview);
                    Check(((SolidColorBrush)border.BorderBrush).Color == Colors.Orange && border.BorderThickness == new Thickness(5), "preview renders error border");
                    previewModel.IsEnabled = false; Pump();
                    Check(!preview.IsEnabled && details.IsEnabled, "disabling preview keeps editor usable");
                    using var other = new WindowCloseScope(new BaseControlTestWindow());
                    Check(((BaseControlViewModel)other.Window.DataContext).Title == "Title", "new test has independent defaults");
                    opened = true;
                }
                catch (Exception ex) { failure = ex; }
                finally { dialog?.Close(); }
            }));
            menu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            if (failure != null) throw new Exception("Base control test window failed", failure);
            Check(opened, "test window opened and was verified");
        }
        finally { main.Close(); }
    }

    private sealed class WindowCloseScope(Window window) : IDisposable
    {
        public Window Window { get; } = window;
        public void Dispose() => Window.Close();
    }
}
