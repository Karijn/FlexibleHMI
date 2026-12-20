using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Calculator.UI;
using VariabeleManager;
using VariabeleManager.Interfaces;

internal static class CalculatorViewChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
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
        var variables = new VariableHandler();
        var registry = new StructTypeRegistry(variables);
        variables.Set("Speed", 12d);
        variables.Set("Outside Temperature", 5d);
        variables.Set("Device", new StructValue("Device", new Dictionary<string, object?> { ["X"] = 3d }));
        for (int i = 0; i < 80; i++) variables.Set($"Property{i:D3}", i);
        var model = new CalculatorViewModel(variables, registry);
        model.Calculations[0].Enabled = false;
        model.AddCalculationCommand.Execute(null);
        model.Calculations[1].Enabled = false;
        var view = new CalculatorView { DataContext = model };
        var window = new Window { Content = view, Width = 900, Height = 520, ShowInTaskbar = false };
        window.Show();
        try
        {
            window.Activate(); Pump();
            var calculationsScroll = (ScrollViewer)view.FindName("CalculationsScroll");
            var properties = (ListBox)view.FindName("AvailablePropertiesList");
            var helpScroll = (ScrollViewer)view.FindName("HelpScroll");
            var help = Descendants(view).OfType<Expander>().Single(item => Equals(item.Header, "Expression help"));
            var propertyScroll = Descendants(properties).OfType<ScrollViewer>().First();
            var propertyPane = (Expander)view.FindName("PropertiesExpander");
            var propertySplitter = (GridSplitter)view.FindName("PropertiesSplitter");
            var filter = (TextBox)view.FindName("PropertyFilter");
            var propertyHeader = (TextBlock)propertyPane.Header;
            Check(propertyHeader.Text == "Available properties" && propertyHeader.LayoutTransform is RotateTransform { Angle: 90 }, "property header is rotated 90 degrees");
            Check(propertyPane.IsExpanded && propertySplitter.IsVisible, "property pane initially expands and has a resize divider");
            double originalWidth = propertyPane.ActualWidth;
            propertySplitter.Focus();
            propertySplitter.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, Keyboard.PrimaryDevice.ActiveSource!, Environment.TickCount, Key.Left) { RoutedEvent = Keyboard.KeyDownEvent }); Pump();
            Check(propertyPane.ActualWidth > originalWidth, "property divider resizes the pane");
            propertySplitter.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, Keyboard.PrimaryDevice.ActiveSource!, Environment.TickCount, Key.Right) { RoutedEvent = Keyboard.KeyDownEvent }); Pump();
            Check(Math.Abs(propertyPane.ActualWidth - originalWidth) < 1, "property divider resizes in both directions");
            propertySplitter.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, Keyboard.PrimaryDevice.ActiveSource!, Environment.TickCount, Key.Left) { RoutedEvent = Keyboard.KeyDownEvent }); Pump();
            double resizedWidth = propertyPane.ActualWidth;
            propertyPane.IsExpanded = false; Pump();
            Check(!propertySplitter.IsVisible && !properties.IsVisible && propertyPane.ActualWidth < resizedWidth, "collapsing property pane returns space");
            Check(propertyHeader.IsVisible && propertyHeader.ActualWidth > 0 && propertyHeader.ActualHeight > 0, "rotated header remains visible when collapsed");
            propertyPane.IsExpanded = true; Pump();
            Check(Math.Abs(propertyPane.ActualWidth - resizedWidth) < 1 && properties.IsVisible, "reopening restores property pane width");
            variables.Set("Aardvark", 1d); variables.Set("zebra", 2d); variables.Set("Middle", 3d); Pump();
            Check(model.AvailableProperties.SequenceEqual(model.AvailableProperties.OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ThenBy(name => name, StringComparer.Ordinal)), "variables remain sorted after additions");
            variables.Remove("Aardvark"); Pump();
            Check(!model.AvailableProperties.Contains("Aardvark") && model.AvailableProperties.SequenceEqual(model.AvailableProperties.OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ThenBy(name => name, StringComparer.Ordinal)), "variables remain sorted after removal");
            filter.Text = "dEvIcE"; Pump();
            Check(properties.Items.Cast<string>().SequenceEqual(["Device", "Device.X"]), "filter matches variable and field names case-insensitively");
            propertyPane.IsExpanded = false; Pump();
            propertyPane.IsExpanded = true; Pump();
            Check(filter.Text == "dEvIcE" && properties.Items.Cast<string>().SequenceEqual(["Device", "Device.X"]), "collapsing retains the filter");
            variables.Set("DeviceExtra", 4d); Pump();
            Check(properties.Items.Cast<string>().SequenceEqual(["Device", "Device.X", "DeviceExtra"]), "filter and sorted ordering update for live variables");
            filter.Clear(); Pump();
            Check(properties.Items.Count == model.AvailableProperties.Count, "clearing filter restores every variable");
            Check(!help.IsExpanded && helpScroll.Visibility == Visibility.Visible && !helpScroll.IsVisible, "help starts collapsed");
            Check(propertyScroll.ScrollableHeight > 0 && calculationsScroll.ScrollableHeight > 0, "property and calculation lists have bounded independent scroll viewers");
            propertyScroll.ScrollToVerticalOffset(70); Pump();
            Check(propertyScroll.VerticalOffset > 0 && calculationsScroll.VerticalOffset == 0, "scrolling properties does not scroll calculations");
            calculationsScroll.ScrollToEnd(); Pump();
            Check(calculationsScroll.VerticalOffset > 0 && propertyScroll.VerticalOffset > 0, "scrolling calculations leaves property scroll position unchanged");
            var splitter = (GridSplitter)view.FindName("HelpSplitter");
            Check(splitter.Visibility == Visibility.Collapsed, "help divider is hidden while collapsed");
            help.IsExpanded = true; Pump();
            Check(helpScroll.IsVisible && helpScroll.ScrollableHeight > 0 && help.TranslatePoint(new Point(), view).Y > calculationsScroll.TranslatePoint(new Point(), view).Y, "expanded help is below the content and scrollable");
            Check(splitter.IsVisible, "help divider is visible while expanded");
            double originalHelpHeight = help.ActualHeight, originalCalculationsHeight = calculationsScroll.ActualHeight;
            splitter.Focus();
            splitter.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, Keyboard.PrimaryDevice.ActiveSource!, Environment.TickCount, Key.Up) { RoutedEvent = Keyboard.KeyDownEvent });
            Pump();
            Check(help.ActualHeight > originalHelpHeight && calculationsScroll.ActualHeight < originalCalculationsHeight, "keyboard splitter resizing grows help and reduces the calculation area");
            splitter.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, Keyboard.PrimaryDevice.ActiveSource!, Environment.TickCount, Key.Down) { RoutedEvent = Keyboard.KeyDownEvent }); Pump();
            Check(Math.Abs(help.ActualHeight - originalHelpHeight) < 1, "keyboard splitter can shrink the help pane");
            splitter.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, Keyboard.PrimaryDevice.ActiveSource!, Environment.TickCount, Key.Up) { RoutedEvent = Keyboard.KeyDownEvent }); Pump();
            double resizedHelpHeight = help.ActualHeight;
            help.IsExpanded = false; Pump();
            Check(splitter.Visibility == Visibility.Collapsed && calculationsScroll.ActualHeight > originalCalculationsHeight, "collapsing returns space to calculations");
            help.IsExpanded = true; Pump();
            Check(Math.Abs(help.ActualHeight - resizedHelpHeight) < 1, "reopening restores the resized help height");
            window.Height = 300; Pump();
            Check(calculationsScroll.ActualHeight >= 79 && helpScroll.ActualHeight > 0 && helpScroll.ScrollableHeight > 0, "shrinking the window retains usable calculation and scrollable help areas");
            window.Height = 520; Pump();
            help.IsExpanded = false; calculationsScroll.ScrollToHome(); Pump();
            var editors = Descendants(view).OfType<TextBox>().Where(item => item.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Expression").ToArray();
            Check(editors.Length == 2, "both calculation expression editors are available");
            void DoubleClick(string name)
            {
                properties.ScrollIntoView(name); Pump();
                var item = properties.ItemContainerGenerator.ContainerFromItem(name) as ListBoxItem
                    ?? throw new InvalidOperationException($"property {name} has no list item");
                item.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent, Source = item });
                Pump();
            }
            model.Calculations[0].Expression = "1 + 2"; Pump();
            DoubleClick("Speed");
            Check(model.Calculations[0].Expression == "Speed1 + 2", "without a prior focus the first expression receives the reference");
            editors[1].Focus(); editors[1].Text = "10 + 20"; editors[1].Select(3, 1); Pump();
            filter.Text = "temperature"; Pump();
            DoubleClick("{Outside Temperature}");
            Check(model.Calculations[1].Expression == "10 {Outside Temperature} 20" && editors[1].CaretIndex == 24, "double-click replaces selection from the filtered list with a formatted name");
            filter.Clear(); Pump();
            Check(model.Calculations[0].Expression == "Speed1 + 2" && editors[1].IsKeyboardFocused, "other expressions remain unchanged and focus returns");
            editors[1].Select(0, 0); DoubleClick("Device.X");
            Check(model.Calculations[1].Expression.StartsWith("Device.X10 ") && editors[1].CaretIndex == "Device.X".Length, "struct-field reference inserts at caret");
            model.RemoveCalculationCommand.Execute(model.Calculations[1]); Pump();
            DoubleClick("Speed");
            Check(model.Calculations[0].Expression == "SpeedSpeed1 + 2", "removed active calculation falls back to a live editor");
            model.Calculations[0].OutputPropertyName = "Result";
            model.Calculations[0].Expression = "1 + "; model.Calculations[0].Enabled = true; Pump();
            editors[0].Focus(); editors[0].Select(4, 0); DoubleClick("Speed");
            Check(model.Calculations[0].Expression == "1 + Speed" && variables.Get<double>("Result") == 13 && editors[0].CaretIndex == 9, "insertion evaluates an enabled calculation and retains the caret while the property list refreshes");
            model.RemoveCalculationCommand.Execute(model.Calculations[0]); Pump();
            DoubleClick("Speed");
            Check(((TextBlock)view.FindName("InsertionStatus")).Text.Contains("Add a calculation"), "missing expression is reported");
        }
        finally { window.Close(); model.OnDocumentItemDetached(); }
    }
}
