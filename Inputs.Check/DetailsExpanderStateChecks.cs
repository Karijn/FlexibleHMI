using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.Templates;
using FlexibleHMI.ViewModels;
using FlexibleHMI.Views;
using Microsoft.Extensions.DependencyInjection;
using VariabeleManager;

internal static class DetailsExpanderStateChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    public static void Run()
    {
        var path = Path.Combine(Path.GetTempPath(), "FlexibleHMI-details-check-" + Guid.NewGuid() + ".json");
        UserSettingsService OpenSettings() => (UserSettingsService)Activator.CreateInstance(typeof(UserSettingsService), BindingFlags.Instance | BindingFlags.NonPublic, null, [path], null)!;
        try
        {
            var settings = OpenSettings();
            Check(settings.GetDetailsExpanderState("Size") is null, "unseen header has no saved state");
            var host = new ContentControl();
            DetailsExpanderState.SetSettings(host, settings);
            var outside = new Expander { Header = "Outside", IsExpanded = true };
            var root = new StackPanel();
            root.Children.Add(host); root.Children.Add(outside);
            var window = new Window { Width = 400, Height = 400, Content = root, ShowInTaskbar = false };
            window.Show();
            try
            {
                var size = new Expander { Header = "Size", IsExpanded = true };
                var state = new Expander { Header = "State", IsExpanded = false };
                var header = new TextBlock();
                header.SetBinding(TextBlock.TextProperty, new Binding("Name") { Source = new { Name = "Channel 1" } });
                var channel = new Expander { Header = header, IsExpanded = true };
                var groupHeader = new DockPanel(); groupHeader.Children.Add(new TextBlock { Text = "Appearance" });
                var group = new Expander { Header = groupHeader, IsExpanded = true, Content = channel };
                var panel = new StackPanel(); panel.Children.Add(size); panel.Children.Add(state); panel.Children.Add(group);
                host.Content = panel; Pump();
                Check(size.IsExpanded && !state.IsExpanded && group.IsExpanded && channel.IsExpanded, "unseen headers retain their defaults");
                size.IsExpanded = false; state.IsExpanded = true; channel.IsExpanded = false; group.IsExpanded = false; outside.IsExpanded = false; Pump();
                Check(settings.GetDetailsExpanderState("Size") == false, "size state is recorded");
                Check(settings.GetDetailsExpanderState("State") == true, "state header is recorded");
                Check(settings.GetDetailsExpanderState("Channel 1") == false, "nested bound header is recorded");
                Check(settings.GetDetailsExpanderState("Appearance") == false, "panel header is recorded");
                Check(settings.GetDetailsExpanderState("Outside") is null, "unrelated expanders are not tracked");
                var replacementSize = new Expander { Header = "Size", IsExpanded = true };
                var replacementState = new Expander { Header = "State", IsExpanded = false };
                var replacement = new StackPanel(); replacement.Children.Add(replacementSize); replacement.Children.Add(replacementState);
                host.Content = replacement; Pump();
                Check(!replacementSize.IsExpanded && replacementState.IsExpanded, "header states survive selection changes");
                settings.SaveWindowPlacement(800, 600, false, false, 1, false);
                var reloaded = OpenSettings();
                Check(reloaded.GetDetailsExpanderState("Size") == false && reloaded.GetDetailsExpanderState("State") == true && reloaded.GetDetailsExpanderState("Channel 1") == false, "header states survive settings reload");
                DetailsExpanderState.SetSettings(host, reloaded);
                host.Content = null; Pump();
                var restored = new Expander { Header = "Size", IsExpanded = true };
                host.Content = restored; Pump();
                Check(!restored.IsExpanded, "reloaded preference is applied to a newly created details view");
                var restoredChannel = new Expander { Header = new TextBlock { Text = "Channel 1" }, IsExpanded = true };
                var restoredGroup = new Expander { Header = "Appearance", IsExpanded = true, Content = restoredChannel };
                host.Content = restoredGroup; Pump();
                Check(!restoredGroup.IsExpanded, "panel header preference restores");
                restoredGroup.IsExpanded = true; Pump();
                Check(!restoredChannel.IsExpanded, "nested header restores when its parent is reopened");
            }
            finally { window.Close(); }
            CheckMainWindow(OpenSettings(), OpenSettings);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    private sealed class Manager(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => -1;
        public override string ChildRule => "Children";
        public override TreeItemNode Copy() => Copy(new Manager(kind));
    }

    private static void CheckMainWindow(UserSettingsService settings, Func<UserSettingsService> openSettings)
    {
        var services = new ServiceCollection();
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        foreach (var kind in kinds) services.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Manager((string)key!));
        using var provider = services.BuildServiceProvider();
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        var variables = new VariableHandler();
        var model = new MainWindowViewModel(DispatchProxy.Create<IConfirmationService, DocumentSizeViewChecks.Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, DocumentSizeViewChecks.Fake<IThemeService>>(), DispatchProxy.Create<ITreeDocumentService, DocumentSizeViewChecks.Fake<ITreeDocumentService>>(),
            new EmptyTreeDocumentVariabeles(), settings, creators, variables: variables);
        model.IsRightExpanded = true;
        var selector = new ViewTemplateSelector(ViewKind.MainView, [], new DataTemplate());
        var window = new MainWindow(model, settings, selector, selector, variables) { ShowInTaskbar = false };
        var first = (ContentControl)window.FindName("FirstContent");
        var second = (ContentControl)window.FindName("SecondContent");
        BindingOperations.ClearBinding(first, ContentControl.ContentProperty);
        BindingOperations.ClearBinding(second, ContentControl.ContentProperty);
        first.ContentTemplateSelector = null; second.ContentTemplateSelector = null;
        var firstHeader = new Expander { Header = "Main detail", IsExpanded = true };
        var secondHeader = new Expander { Header = "Selected detail", IsExpanded = true };
        first.Content = firstHeader; second.Content = secondHeader;
        window.Show(); Pump();
        firstHeader.IsExpanded = false; secondHeader.IsExpanded = false; Pump();
        Check(settings.GetDetailsExpanderState("Main detail") == false && settings.GetDetailsExpanderState("Selected detail") == false, "both actual details hosts track their headers");
        window.Close();
        var saved = openSettings();
        Check(saved.GetDetailsExpanderState("Main detail") == false && saved.GetDetailsExpanderState("Selected detail") == false, "closing the main window persists both hosts");
    }
}
