using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Controls.UI;
using ColorPicker;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;
using PropertyManager.Interfaces;
using VUMeter.UI;

internal static class VUMeterDetailsChecks
{
    private static object? Get(object item, string property) => item.GetType().GetProperty(property)!.GetValue(item);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        variables.Set("level", 20d);
        variables.Set("other", -10d);
        variables.Set("legend", true);
        var services = new ServiceCollection();
        services.AddSingleton<IVariableHandler>(variables);
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        services.AddSingleton(resources);
        var registrator = new AddinRegistrator();
        registrator.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        registrator.InitializeAddIn(provider, new DataTemplateManager(resources));
        var type = typeof(VUMeterView).Assembly.GetType("VUMeter.UI.VUMeterViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        var registrations = provider.GetServices<ViewTemplateRegistration>().Where(item => item.ViewModelType == type).ToArray();
        Check(registrations.Length == 2 && registrations.Any(item => item.View == ViewKind.MainView && item.Template.LoadContent() is VUMeterDetails)
            && registrations.Any(item => item.View == ViewKind.DetailsView && ReferenceEquals(item.Template, resources["DefaultDetailsTemplate"])), "meter panel template registration");
        Check(Application.Current.Resources.Contains(new DataTemplateKey(type)), "meter implicit template remains registered for containers");
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new VUMeterView { DataContext = model, Width = 500, Height = 300 };
        var details = new VUMeterDetails { DataContext = model, Width = 300 };
        var layout = new StackPanel { Orientation = Orientation.Horizontal };
        layout.Children.Add(view);
        layout.Children.Add(details);
        var window = new Window { Content = layout, Width = 900, Height = 700, ShowInTaskbar = false };
        window.Show();
        Pump();
        foreach (var (groupName, header, names) in new[]
        {
            ("SizeGroup", "Size and aspect ratio", new[] { "WidthSelector", "HeightSelector", "KeepAspectRatioEditor" }),
            ("TitleGroup", "Title", new[] { "TitleSelector", "TitleColorSelector", "TitleFontSourceSelector", "TitleFontSelector", "TitleFontSizeSelector", "LegendSelector", "TextColorSelector" }),
            ("SubtitleGroup", "Subtitle", new[] { "SubtitleSelector", "SubtitleColorSelector", "SubtitleFontSourceSelector", "SubtitleFontSelector", "SubtitleFontSizeSelector" }),
            ("ColorGroup", "Colors", new[] { "BorderColorSelector", "BackColorSelector", "DisabledBackColorSelector" }),
            ("ScaleGroup", "Scale", new[] { "ScaleColorSelector", "ShowScaleSelector", "ScaleStepsSelector" })
        })
        {
            var group = (Expander)details.FindName(groupName);
            var children = Descendants(group).ToArray();
            Check(group.IsExpanded && Equals(group.Header, header) && names.All(name => children.Contains(details.FindName(name))), header + " group contains its settings");
            var emptyErrors = children.OfType<TextBlock>().Where(text => text.Text == "" && text.Foreground is SolidColorBrush brush && brush.Color == Colors.Firebrick).ToArray();
            Check(emptyErrors.Length > 0 && emptyErrors.All(text => text.Visibility == Visibility.Collapsed && text.ActualHeight == 0), header + " empty status rows consume no space");
            var expandedHeight = group.ActualHeight;
            group.IsExpanded = false;
            Pump();
            Check(group.ActualHeight < expandedHeight && !((FrameworkElement)details.FindName(names[0])).IsVisible, header + " group collapses vertically");
            group.IsExpanded = true;
            Pump();
            Check(((FrameworkElement)details.FindName(names[0])).IsVisible, header + " group reopens");
        }
        var titleGroup = (Expander)details.FindName("TitleGroup");
        var legendControl = (FrameworkElement)details.FindName("LegendSelector");
        titleGroup.IsExpanded = false;
        Pump();
        Check(!legendControl.IsVisible, "collapsing title hides legend controls");
        titleGroup.IsExpanded = true;
        Pump();
        Check(legendControl.IsVisible && details.FindName("LegendGroup") is null, "reopening title shows legend without a separate group");
        var angleGroup = (Expander)details.FindName("AngleGroup");
        Check(Equals(angleGroup.Header, "Angles and needles") && Descendants(angleGroup).OfType<Button>().Any(button => Equals(button.Content, "Add input")), "angle group includes input management");
        VUMeterAppearanceChecks.Run(model, variables, view, details, layout);
        VUMeterTextChecks.Run(model, variables, view, details, layout);
        VUMeterTypographyChecks.Run(model, variables, view, details, layout);

        Check(!Descendants(view).OfType<Button>().Any() && !Descendants(view).OfType<ComboBox>().Any(), "settings are absent from meter view");
        var add = Descendants(details).OfType<Button>().Single(button => Equals(button.Content, "Add input"));
        ((IInvokeProvider)new ButtonAutomationPeer(add)).Invoke();
        Pump();
        var inputs = (IList)Get(model, "Inputs")!;
        Check(inputs.Count == 2, "add input through details");
        var second = inputs[1]!;
        var angleSelector = Descendants(details).OfType<PropertyValueSelector>().Single(item => ReferenceEquals(item.DataContext, second) && item.Kind == PropertyValueKind.Number);
        var needleGroups = Descendants(angleGroup).OfType<GroupBox>().Where(group => inputs.Cast<object>().Any(input => ReferenceEquals(group.DataContext, input))).ToArray();
        Check(needleGroups.Length == 2 && needleGroups.All(group => Descendants(group).OfType<PropertyValueSelector>().Count() == 3 && Descendants(group).OfType<Button>().Any(button => Equals(button.Content, "Remove"))), "each needle groups its name, angle, color and remove button");
        var needleGroup = needleGroups.Single(group => ReferenceEquals(group.DataContext, second));
        Check(Descendants(needleGroup).Contains(angleSelector) && needleGroup.Header is TextBlock heading && heading.Text == "Needle: Direct value", "new needle is in its own labeled group");
        var emptyStatuses = Descendants(needleGroup).OfType<TextBlock>().Where(text => text.Text == "" && text.Foreground is SolidColorBrush brush && brush.Color == Colors.Firebrick).ToArray();
        Check(emptyStatuses.Length >= 3 && emptyStatuses.All(text => text.Visibility == Visibility.Collapsed && text.ActualHeight == 0), $"empty status messages occupy no vertical space: {emptyStatuses.Length}, {string.Join(", ", emptyStatuses.Select(text => $"{text.Visibility}/{text.ActualHeight}"))}");
        var angleHeight = angleGroup.ActualHeight;
        angleGroup.IsExpanded = false;
        Pump();
        Check(angleGroup.ActualHeight < angleHeight && !angleSelector.IsVisible, "needle section collapses vertically");
        angleGroup.IsExpanded = true;
        Pump();
        Check(angleSelector.IsVisible && inputs.Count == 2, "needle section reopens without losing inputs");
        var angleSource = (ComboBox)angleSelector.FindName("SourceSelector");
        var angleLiteral = (TextBox)angleSelector.FindName("LiteralEditor");
        void SelectAngle(string text) => angleSource.SelectedItem = angleSource.Items.Cast<object>().Single(item =>
            (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)! == text);
        var angleDirty = 0;
        ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => angleDirty++;
        Check(angleSelector.IsValid && (bool)Get(second, "IsAvailable")! && (double)Get(second, "Angle")! == 0, "new input defaults to a direct zero angle");
        void CommitAngle()
        {
            Check(angleLiteral.Focus(), "angle editor receives keyboard focus");
            Pump();
            Check(angleSource.Focus(), "moving focus commits angle");
            Pump();
        }
        angleLiteral.Text = "60";
        CommitAngle();
        Pump();
        Check((double)Get(second, "DirectAngle")! == 60 && (double)Get(second, "Angle")! == 50 && (bool)Get(second, "IsPeakActive")! && angleDirty == 1, "direct angle clamps, updates peak and dirties document");
        angleLiteral.Text = "NaN";
        CommitAngle();
        Pump();
        Check(!angleSelector.IsValid && angleSelector.Status.Length > 0 && (double)Get(second, "DirectAngle")! == 60 && (double)Get(second, "Angle")! == 50 && angleDirty == 1, "invalid direct angle leaves last valid value");
        angleLiteral.Text = "60";
        SelectAngle("Property: level");
        var color = Descendants(details).OfType<PropertyValueSelector>().Single(item => ReferenceEquals(item.DataContext, second) && item.Kind == PropertyValueKind.Color);
        var colorEditor = (SingleColorPicker)color.FindName("ColorEditor");
        colorEditor.SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Red);
        Pump();
        Check((string)Get(second, "PropertyName")! == "level" && (string)Get(second, "Color")! == "#FFFF0000" && (double)Get(second, "DirectAngle")! == 60, "details update property and retain direct angle");
        Check(needleGroup.Header is TextBlock propertyHeading && propertyHeading.Text == "Needle: level", "needle header follows the selected property");
        Check(Descendants(view).OfType<Line>().Any(line => line.Stroke is SolidColorBrush brush && brush.Color == Colors.Red
            && line.RenderTransform is RotateTransform rotation && rotation.Angle == 20), "meter displays configured needle");
        colorEditor.SetCurrentValue(PickerControlBase.SelectedColorProperty, Color.FromArgb(0x80, 1, 2, 3));
        Pump();
        Check((string)Get(second, "EffectiveColor")! == "#80010203", "direct ARGB color applied");
        variables.Set("appearance", new StructValue("Appearance", new Dictionary<string, object?> { ["color"] = System.Drawing.Color.Blue }));
        Pump();
        var colorSource = (ComboBox)color.FindName("SourceSelector");
        colorSource.SelectedItem = colorSource.Items.Cast<object>().Single(item => (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)! == "Property: appearance.color");
        Pump();
        Check((string)Get(second, "ColorProperty")! == "appearance.color" && (string)Get(second, "EffectiveColor")! == "#FF0000FF" && (string)Get(second, "Color")! == "#80010203", "struct color property and retained direct color");
        Check(Descendants(view).OfType<Line>().Any(line => line.Stroke is SolidColorBrush brush && brush.Color == Colors.Blue && line.RenderTransform is RotateTransform rotation && rotation.Angle == 20), "property color renders on needle");
        var colorSaved = ((ITreeItemDocumentData)model).SaveDocumentData();
        var colorCopy = model.Copy();
        Check(((ITreeItemDocumentData)colorCopy).SaveDocumentData().GetRawText() == colorSaved.GetRawText(), "color source and direct color survive copy");
        var colorCopyInput = ((IList)Get(colorCopy, "Inputs")!)[1]!;
        Check((string)Get(colorCopyInput, "EffectiveColor")! == "#FF0000FF" && (string)Get(colorCopyInput, "Color")! == "#80010203", "copied color source resolves");
        Check(((IPropertyUsageProvider)model).GetPropertyReferences().Any(reference => reference.PropertyName == "appearance.color" && reference.RootPropertyName == "appearance"), "color property usage includes struct root");
        var beforeColorUpdate = angleDirty;
        variables.TrySetStructField("appearance", "color", System.Drawing.Color.Green);
        Pump();
        Check((string)Get(second, "EffectiveColor")! == "#FF008000" && angleDirty == beforeColorUpdate, "live color update does not dirty document");
        variables.Remove("appearance");
        Pump();
        Check(Get(second, "EffectiveColor") is null && ((string)Get(second, "ColorStatus")!).Length > 0 && (string)Get(second, "ColorProperty")! == "appearance.color", "missing color hides needle and reports error");
        variables.Set("appearance", new StructValue("Appearance", new Dictionary<string, object?> { ["color"] = System.Drawing.Color.Blue }));
        Pump();
        Check((string)Get(second, "EffectiveColor")! == "#FF0000FF", "color property recovers");
        colorSource.SelectedIndex = 0;
        Pump();
        Check((string)Get(second, "EffectiveColor")! == "#80010203" && colorEditor.SelectedColor == Color.FromArgb(0x80, 1, 2, 3), "direct color restored");
        colorEditor.SetCurrentValue(PickerControlBase.SelectedColorProperty, Colors.Red);
        var beforeLiveUpdate = angleDirty;
        variables.Set("level", 35d);
        Pump();
        Check((double)Get(second, "Angle")! == 35 && angleDirty == beforeLiveUpdate && Descendants(view).OfType<Line>().Any(line => line.RenderTransform is RotateTransform rotation && rotation.Angle == 35), "meter needle follows live property without dirtying document");
        variables.Remove("level");
        Pump();
        Check(!angleSelector.IsValid && !(bool)Get(second, "IsAvailable")! && (string)Get(second, "PropertyName")! == "level", "missing property stays selected and needle hides");
        variables.Set("level", 10);
        Pump();
        Check(angleSelector.IsValid && (double)Get(second, "Angle")! == 10, "integer property restores needle");
        variables.Set("device", new StructValue("Device", new Dictionary<string, object?> { ["angle"] = -12d }));
        Pump();
        SelectAngle("Property: device.angle");
        Check((double)Get(second, "Angle")! == -12, "selector binds a struct field");
        variables.TrySetStructField("device", "angle", -20d);
        Pump();
        Check((double)Get(second, "Angle")! == -20, "struct field updates needle");
        angleSource.SelectedIndex = 0;
        Pump();
        Check((double)Get(second, "Angle")! == 50 && (string)Get(second, "DisplayName")! == "Direct value" && (bool)Get(second, "IsPeakActive")!, "return to retained direct angle");
        Check(needleGroup.Header is TextBlock directHeading && directHeading.Text == "Needle: Direct value", "needle header returns to the direct value label");
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            foreach (var culture in new[] { "en-US", "nl-NL" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                angleLiteral.Text = "";
                var text = (-12.5).ToString(CultureInfo.CurrentCulture);
                foreach (var character in text)
                {
                    angleLiteral.Text += character;
                    Pump();
                }
                Check(angleLiteral.Text == text, $"fractional text retained while editing in {culture}");
                CommitAngle();
                Pump();
                Check(angleSelector.IsValid && (double)Get(second, "DirectAngle")! == -12.5 && (double)Get(second, "Angle")! == -12.5, $"fractional angle committed in {culture}");
                Check(Descendants(view).OfType<Line>().Any(line => line.Stroke is SolidColorBrush brush && brush.Color == Colors.Red && line.RenderTransform is RotateTransform rotation && rotation.Angle == -12.5), "fractional angle rendered");
            }
        }
        finally { CultureInfo.CurrentCulture = originalCulture; }
        angleLiteral.Text = (-12.5).ToString(CultureInfo.CurrentCulture);
        SelectAngle("Property: level");
        Pump();
        Check((double)Get(second, "DirectAngle")! == -12.5, "source switching commits a pending fractional angle");
        layout.Children.Remove(details);
        Pump();
        variables.Set("level", 11);
        Check((double)Get(second, "Angle")! == 11, "needle follows property while selector is unloaded");
        variables.Set("level", 10);
        layout.Children.Add(details);
        Pump();

        var nameSelector = Descendants(details).OfType<PropertyValueSelector>().Single(item => ReferenceEquals(item.DataContext, second) && item.Kind == PropertyValueKind.String);
        var nameEditor = (TextBox)nameSelector.FindName("LiteralEditor");
        var nameSource = (ComboBox)nameSelector.FindName("SourceSelector");
        nameEditor.Text = "Left channel";
        Pump();
        Check((string)Get(second, "NeedleName")! == "Left channel" && (string)Get(second, "DisplayName")! == "Left channel" && needleGroup.Header is TextBlock directName && directName.Text == "Needle: Left channel" && Descendants(view).OfType<TextBlock>().Any(label => ReferenceEquals(label.DataContext, second) && label.Text == "Left channel"), "direct needle name updates group and legend");
        variables.Set("needleInfo", new StructValue("Needle", new Dictionary<string, object?> { ["name"] = "Property name" }));
        Pump();
        nameSource.SelectedItem = nameSource.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName")! == "Property: needleInfo.name");
        Pump();
        Check((string)Get(second, "NameProperty")! == "needleInfo.name" && (string)Get(second, "DisplayName")! == "Property name" && (string)Get(second, "NeedleName")! == "Left channel", "name property uses struct field and retains direct name");
        Check(((IPropertyUsageProvider)model).GetPropertyReferences().Any(reference => reference.PropertyName == "needleInfo.name" && reference.RootPropertyName == "needleInfo"), "needle name property usage includes struct root");
        var beforeNameUpdate = angleDirty;
        variables.TrySetStructField("needleInfo", "name", "Live name");
        Pump();
        Check((string)Get(second, "DisplayName")! == "Live name" && angleDirty == beforeNameUpdate && needleGroup.Header is TextBlock liveName && liveName.Text == "Needle: Live name", "live name updates without dirtying document");
        ((IDocumentItemDetached)model).OnDocumentItemDetached();
        variables.TrySetStructField("needleInfo", "name", "Reattached name");
        Pump();
        Check((string)Get(second, "DisplayName")! == "Live name", "detached needle ignores name changes");
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        Pump();
        Check((string)Get(second, "DisplayName")! == "Reattached name" && angleDirty == beforeNameUpdate, "reattachment refreshes the name without dirtying the document");
        variables.Set("needleInfo", new StructValue("Needle", new Dictionary<string, object?> { ["name"] = 42 }));
        Pump();
        Check((string)Get(second, "DisplayName")! == "Left channel" && ((string)Get(second, "NameStatus")!).Length > 0 && !nameSelector.IsValid && Descendants(needleGroup).OfType<TextBlock>().Any(text => text.Text == (string)Get(second, "NameStatus")! && text.IsVisible), "invalid name property reports error and uses direct name");
        variables.Remove("needleInfo");
        Pump();
        Check((string)Get(second, "NameProperty")! == "needleInfo.name" && (string)Get(second, "DisplayName")! == "Left channel", "missing name property remains selected");
        variables.Set("needleInfo", new StructValue("Needle", new Dictionary<string, object?> { ["name"] = "Recovered name" }));
        Pump();
        Check((string)Get(second, "DisplayName")! == "Recovered name" && nameSelector.IsValid, "name property recovers");
        nameSource.SelectedIndex = 0;
        Pump();
        Check((string)Get(second, "DisplayName")! == "Left channel" && nameEditor.Text == "Left channel", "direct needle name is restored");
        nameEditor.Text = "";
        Pump();
        Check((string)Get(second, "NeedleName")! == "" && (string)Get(second, "DisplayName")! == "", "explicitly empty needle name is retained");
        nameEditor.Text = "Left channel";
        nameSource.SelectedItem = nameSource.Items.Cast<object>().Single(item => (string)Get(item, "DisplayName")! == "Property: needleInfo.name");
        Pump();

        var selector = (PropertyValueSelector)details.FindName("LegendSelector");
        var source = (ComboBox)selector.FindName("SourceSelector");
        var literal = (CheckBox)selector.FindName("BooleanEditor");
        void SelectSource(string text) => source.SelectedItem = source.Items.Cast<object>().Single(item =>
            (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)! == text);
        var dirty = 0;
        ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
        Check(selector.Kind == PropertyValueKind.Boolean && selector.IsValid && literal.IsChecked == false, "legend selector loads manual setting");
        literal.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        Pump();
        Check((bool)Get(model, "ShowLegend")! && (bool)Get(model, "EffectiveShowLegend")! && dirty == 1, "manual legend edit updates model");
        SelectSource("Property: legend");
        Pump();
        Check((string)Get(model, "ShowLegendProperty")! == "legend" && (bool)Get(model, "ShowLegend")! && (bool)Get(model, "EffectiveShowLegend")!, "property selection retains manual setting");
        var dirtyBeforeUpdate = dirty;
        variables.Set("legend", false);
        Pump();
        Check(!(bool)Get(model, "EffectiveShowLegend")! && dirty == dirtyBeforeUpdate, "legend follows live property without dirtying document");
        variables.Remove("legend");
        Pump();
        Check(!selector.IsValid && (string)Get(model, "ShowLegendProperty")! == "legend" && !(bool)Get(model, "EffectiveShowLegend")!, "missing legend property remains selected and hides legend");
        variables.Set("legend", 1);
        Pump();
        Check(!selector.IsValid && !(bool)Get(model, "EffectiveShowLegend")!, "wrong property type hides legend");
        variables.Set("legend", true);
        Pump();
        Check(selector.IsValid && (bool)Get(model, "EffectiveShowLegend")!, "restored Boolean property recovers");
        var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
        Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "meter settings survive copy");
        var restored = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
        Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "meter settings survive save and load");
        source.SelectedIndex = 0;
        Pump();
        Check((string)Get(model, "ShowLegendProperty")! == "" && (bool)Get(model, "EffectiveShowLegend")! && literal.IsChecked == true, "return to retained direct value");

        var remove = Descendants(details).OfType<Button>().Single(button => Equals(button.Content, "Remove") && ReferenceEquals(button.DataContext, second));
        ((IInvokeProvider)new ButtonAutomationPeer(remove)).Invoke();
        Pump();
        Check(inputs.Count == 1, "remove input through details");
        ((ITreeItemDocumentData)model).LoadDocumentData(saved);
        Pump();
        Check(selector.PropertyName == "legend" && selector.IsValid && (bool)Get(model, "EffectiveShowLegend")!, "loading restores selector and live legend");
        var restoredInput = ((IList)Get(model, "Inputs")!)[1]!;
        Check((double)Get(restoredInput, "DirectAngle")! == -12.5 && (string)Get(restoredInput, "PropertyName")! == "level" && (double)Get(restoredInput, "Angle")! == 10, "saved fractional angle retained while property selected");
        Check((string)Get(restoredInput, "NeedleName")! == "Left channel" && (string)Get(restoredInput, "NameProperty")! == "needleInfo.name" && (string)Get(restoredInput, "DisplayName")! == "Recovered name", "saved needle name and property restore");
        var restoredAngle = Descendants(details).OfType<PropertyValueSelector>().Single(item => ReferenceEquals(item.DataContext, restoredInput) && item.Kind == PropertyValueKind.Number);
        ((ComboBox)restoredAngle.FindName("SourceSelector")).SelectedIndex = 0;
        Pump();
        Check((double)Get(restoredInput, "Angle")! == -12.5 && (bool)Get(restoredInput, "IsAvailable")!, "restored fractional angle drives the needle");
        using var legacy = JsonDocument.Parse("{\"Inputs\":[{\"PropertyName\":\"\",\"Color\":\"Black\"},{\"PropertyName\":\"level\",\"Color\":\"Red\"}]}");
        ((ITreeItemDocumentData)model).LoadDocumentData(legacy.RootElement);
        var legacyInputs = (IList)Get(model, "Inputs")!;
        Check(!(bool)Get(legacyInputs[0]!, "IsAvailable")! && Get(legacyInputs[0]!, "DirectAngle") is null && (double)Get(legacyInputs[1]!, "Angle")! == 10, "legacy empty and property inputs retain behavior");
        Check((string)Get(legacyInputs[0]!, "DisplayName")! == "Direct value" && (string)Get(legacyInputs[1]!, "DisplayName")! == "level", "legacy inputs retain source-based labels");
        ((IDocumentItemDetached)model).OnDocumentItemDetached();
        window.Close();
    }
}
