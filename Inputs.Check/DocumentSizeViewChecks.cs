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
    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        yield return node;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            foreach (var child in Descendants(VisualTreeHelper.GetChild(node, i))) yield return child;
    }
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
            var border = (Border)window.FindName("DocumentSurface");
            var boundary = (Border)window.FindName("DocumentSizeBoundary");
            var boundaryEditor = (CheckBox)window.FindName("ShowSizeBoundariesEditor");
            var zoom = (Slider)window.FindName("DocumentZoom");
            var contentBorder = (Border)window.FindName("DocumentContentBorder");
            var outerArea = (Border)window.FindName("DocumentOuterArea");
            Check(border.Width == 200 && border.Height == 100 && border.ClipToBounds, "document dimensions and clipping");
            Check(ReferenceEquals(contentBorder.Child, document) && document.Clip is null && Math.Abs(document.ActualWidth - 200) < 1 && Math.Abs(document.ActualHeight - 100) < 1, "document content is inside the border with unchanged default layout");
            var appearance = model.DocumentSize.Appearance;
            appearance.CornerRadius = 30; Pump();
            Check(document.Clip is RectangleGeometry rounded && !rounded.FillContains(new Point(0, 0)) && rounded.FillContains(new Point(30, 30)), "rounded corners clip overflowing controls");
            appearance.Margin = 10; appearance.Padding = 8; appearance.BorderWidth = 2; appearance.CornerRadius = 12;
            appearance.BorderColor = Colors.Red; appearance.InnerColor = Colors.AliceBlue; appearance.OuterColor = Colors.Blue;
            Pump();
            Check(contentBorder.Margin == new Thickness(10) && contentBorder.Padding == new Thickness(8) && contentBorder.BorderThickness == new Thickness(2) && contentBorder.CornerRadius == new CornerRadius(12), "border dimensions are applied");
            Check(((SolidColorBrush)contentBorder.BorderBrush).Color == Colors.Red && ((SolidColorBrush)contentBorder.Background).Color == Colors.AliceBlue && ((SolidColorBrush)outerArea.Background).Color == Colors.Blue, "border and background colors are applied");
            var contentOrigin = document.TranslatePoint(new Point(), border);
            Check(Math.Abs(document.ActualWidth - 160) < 1 && Math.Abs(document.ActualHeight - 60) < 1 && Math.Abs(contentOrigin.X - 20) < 1 && Math.Abs(contentOrigin.Y - 20) < 1, $"margin border and padding inset the document content: {document.ActualWidth} x {document.ActualHeight} at {contentOrigin}");
            Check(document.Clip is RectangleGeometry contentClip && contentClip.Rect == new Rect(0, 0, 160, 60) && !contentClip.FillContains(new Point(161, 30)), "controls are clipped to the content area");
            Check(model.IsDirty, "appearance edits dirty the document");
            Check(boundary.Visibility == Visibility.Collapsed && !boundary.IsHitTestVisible && boundaryEditor.IsChecked == false, "boundary is initially hidden and does not intercept input");
            boundaryEditor.IsChecked = true; Pump();
            Check(model.DocumentSize.ShowSizeBoundaries && boundary.Visibility == Visibility.Visible && model.IsDirty, "boundary checkbox shows outline and dirties document");
            Check(Math.Abs(boundary.ActualWidth - 200) < 1 && Math.Abs(boundary.ActualHeight - 100) < 1, "boundary matches document size without changing it");
            boundaryEditor.IsChecked = false; Pump();
            Check(boundary.Visibility == Visibility.Collapsed, "boundary can be hidden");
            variables.Set("docBoundary", true); variables.Set("docMargin", 4d);
            variables.Set("docBrush", new LinearGradientBrush(Colors.Red, Colors.Blue, 0));
            model.DocumentSize.BoundaryBinding.PropertyName = "docBoundary";
            appearance.Bindings[nameof(appearance.Margin)].PropertyName = "docMargin";
            appearance.Bindings[nameof(appearance.InnerColor)].PropertyName = "docBrush"; Pump();
            Check(boundary.Visibility == Visibility.Visible && contentBorder.Margin == new Thickness(4) && contentBorder.Background is LinearGradientBrush, "variable sources update the actual document");
            Task.Run(() => { variables.Set("docBoundary", false); variables.Set("docMargin", 6d); }).GetAwaiter().GetResult(); Pump();
            Check(boundary.Visibility == Visibility.Collapsed && contentBorder.Margin == new Thickness(6), "worker-thread variable updates reach the document");
            model.DocumentSize.BoundaryBinding.PropertyName = "";
            appearance.Bindings[nameof(appearance.Margin)].PropertyName = "";
            appearance.Bindings[nameof(appearance.InnerColor)].PropertyName = ""; Pump();
            var tabs = (TabControl)window.FindName("DocumentTabs");
            Check(tabs.Items.Count > 1 && ((TabItem)tabs.Items[1]).Header.Equals("Document properties"), "document properties is second tab");
            zoom.Value = 2; Pump();
            Check(border.LayoutTransform is ScaleTransform { ScaleX: 2, ScaleY: 2 } && border.Width == 200, "zoom scales without changing dimensions");
            variables.Set("width", 320);
            model.DocumentSize.WidthSource = "width"; boundaryEditor.IsChecked = true; Pump();
            Check(border.Width == 320 && Math.Abs(boundary.ActualWidth - 320) < 1, "variable resizes document and boundary");
            using var searchProvider = new ServiceCollection().AddSingleton(model).BuildServiceProvider();
            var search = new VariabeleUsageSearch(searchProvider);
            var usage = search.FindUsages("width").Single();
            Check(usage.Location == "Width" && search.TrySelectUsage(usage), "document variable usage is searchable");
            Pump();
            Check(tabs.SelectedIndex == 1, "document usage opens properties tab");
            var selectors = Descendants(window).OfType<Controls.UI.PropertyValueSelector>().Where(item => item.DataContext == appearance || item.DataContext == model.DocumentSize).ToArray();
            Check(selectors.Length == 10, $"all ten document properties have source selectors: {selectors.Length}");
            var originalSettings = model.DocumentSize.Save();
            foreach (var sourceSelector in selectors)
            {
                var originalSource = sourceSelector.PropertyName;
                var row = (Grid)LogicalTreeHelper.GetParent(sourceSelector)!;
                var parent = (StackPanel)LogicalTreeHelper.GetParent(row)!;
                var directEditor = (FrameworkElement)row.Children[1];
                var status = (TextBlock)parent.Children[parent.Children.IndexOf(row) + 1];
                var name = System.Windows.Automation.AutomationProperties.GetName(sourceSelector);
                sourceSelector.SetCurrentValue(Controls.UI.PropertyValueSelector.PropertyNameProperty, ""); Pump();
                Check(directEditor.Visibility == Visibility.Visible, $"{name} shows the direct editor");
                var sourcePosition = sourceSelector.TranslatePoint(new Point(), row);
                var editorPosition = directEditor.TranslatePoint(new Point(), row);
                Check(Grid.GetRow(sourceSelector) == 0 && Grid.GetRow(directEditor) == 0 && Grid.GetColumn(directEditor) == 1 && editorPosition.X >= sourcePosition.X + sourceSelector.ActualWidth - 0.1 && Math.Abs(editorPosition.Y - sourcePosition.Y) < 16 && directEditor.ActualWidth > 0, $"{name} positions the direct editor beside the selector");
                double directSelectorWidth = sourceSelector.ActualWidth;
                sourceSelector.SetCurrentValue(Controls.UI.PropertyValueSelector.PropertyNameProperty, "missingDocumentVariable"); Pump();
                Check(directEditor.Visibility == Visibility.Collapsed && status.Visibility == Visibility.Visible && status.Text.Contains("missingDocumentVariable"), $"{name} hides the direct editor but reports an unavailable source");
                Check(sourceSelector.ActualWidth > directSelectorWidth, $"{name} uses the space released by the direct editor");
                sourceSelector.SetCurrentValue(Controls.UI.PropertyValueSelector.PropertyNameProperty, ""); Pump();
                Check(directEditor.Visibility == Visibility.Visible, $"{name} restores the direct editor");
                sourceSelector.SetCurrentValue(Controls.UI.PropertyValueSelector.PropertyNameProperty, originalSource); Pump();
            }
            Check(model.DocumentSize.Save() == originalSettings, "changing sources preserves all direct fallback values");
            var marginSelector = selectors.Single(item => System.Windows.Automation.AutomationProperties.GetName(item) == "Document margin source");
            marginSelector.SetCurrentValue(Controls.UI.PropertyValueSelector.PropertyNameProperty, "docMargin"); Pump();
            Check(appearance.Bindings[nameof(appearance.Margin)].PropertyName == "docMargin" && contentBorder.Margin == new Thickness(6), "source selector updates document binding");
            Check(search.FindUsages("docMargin").Any(item => item.Location == "Margin"), "appearance source is searchable");
            marginSelector.SetCurrentValue(Controls.UI.PropertyValueSelector.PropertyNameProperty, ""); Pump();
            var marginEditor = (TextBox)window.FindName("DocumentMarginEditor");
            marginEditor.Text = "-1"; marginEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump();
            Check(Validation.GetHasError(marginEditor) && appearance.Margin == 10, "invalid margin is shown without changing the model");
            var marginRow = (Grid)LogicalTreeHelper.GetParent(marginEditor)!;
            var validationMessage = (TextBlock)marginRow.Children[2];
            Check(validationMessage.IsVisible && !string.IsNullOrWhiteSpace(validationMessage.Text) && validationMessage.TranslatePoint(new Point(), marginRow).Y >= marginEditor.TranslatePoint(new Point(), marginRow).Y + marginEditor.ActualHeight - 0.1, "numeric validation message appears below the selector and direct editor");
            marginEditor.Text = "15"; marginEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource(); Pump();
            Check(!Validation.GetHasError(marginEditor) && appearance.Margin == 15 && contentBorder.Margin == new Thickness(15), "margin editor updates the document");
            var colorEditor = Descendants(window).OfType<Controls.UI.SingleColorPicker>().Single(picker => picker.DataContext == appearance && picker.SelectedColor == Colors.Blue);
            colorEditor.SetCurrentValue(ColorPicker.PickerControlBase.SelectedColorProperty, Colors.Green); Pump();
            Check(appearance.OuterColor == Colors.Green && ((SolidColorBrush)outerArea.Background).Color == Colors.Green, "color editor updates the document");
            colorEditor.SetCurrentValue(ColorPicker.PickerControlBase.SelectedColorProperty, Colors.Blue); Pump();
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
            Check(boundary.Visibility == Visibility.Visible && !boundary.IsHitTestVisible, "enabled boundary remains visible and non-interactive in full screen");
            Check(ReferenceEquals(contentBorder.Child, document) && contentBorder.BorderThickness == new Thickness(2) && ((SolidColorBrush)outerArea.Background).Color == Colors.Blue, "appearance remains applied in full screen");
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
