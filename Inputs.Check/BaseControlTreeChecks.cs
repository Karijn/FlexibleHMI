using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Controls.UI;
using FlexibleHMI.Interfaces;
using FlexibleHMI.Services;
using FlexibleHMI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

internal static class BaseControlTreeChecks
{
    private sealed class Node(string kind) : TreeItemNode
    {
        public override string Kind => kind;
        public override int MaxChildren => -1;
        public override string ChildRule => "Children";
        public override TreeItemNode Copy() => Copy(new Node(kind));
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }

    public static void Run()
    {
        var services = new ServiceCollection();
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        services.AddSingleton(resources);
        services.AddSingleton<PropertyManager.Interfaces.IVariableHandler>(new PropertyManager.VariableHandler());
        var registrators = FlexibleHMI.App.RegisterAddinServices(services, [typeof(BaseControlRegistrator).Assembly]);
        Check(registrators.OfType<BaseControlRegistrator>().Count() == 1, "application discovers base control add-in");
        var kinds = new[] { "propertymanager", "calculation", "functiongenerator", "communicationManager" };
        foreach (var kind in kinds) services.AddKeyedTransient<TreeItemNode>(kind, (_, key) => new Node((string)key!));
        using var provider = services.BuildServiceProvider();
        foreach (var registrator in registrators) registrator.InitializeAddIn(provider, new DataTemplateManager(resources));
        var option = provider.GetRequiredKeyedService<TreeItemOption>("base-control");
        var node = (BaseControlViewModel)option.Create();
        Check(node.Kind == "base-control" && node.MaxChildren == 0 && !node.CanAcceptChildren, "registered leaf option creates base control");
        var creators = kinds.ToDictionary(kind => kind, kind => new TreeItemOption(kind, kind, "Managers", kind, TreeItemOption.CreateDiamondImage(Colors.Red), provider));
        creators.Add(option.Kind, option);
        var properties = DispatchProxy.Create<ITreeDocumentProperties, GridDragChecks.Fake<ITreeDocumentProperties>>();
        var documentService = new TreeDocumentService(creators, properties);
        var tree = new MainWindowViewModel(DispatchProxy.Create<IConfirmationService, GridDragChecks.Fake<IConfirmationService>>(),
            DispatchProxy.Create<IThemeService, GridDragChecks.Fake<IThemeService>>(), documentService, properties,
            DispatchProxy.Create<IUserSettingsService, GridDragChecks.Fake<IUserSettingsService>>(), creators);
        Check(tree.Drop(new TreeDragData(null, option), null, DropPosition.Child, false, out var dropped) && dropped is BaseControlViewModel && tree.RootItems.Contains(dropped), "drag option into document tree");
        var templates = provider.GetServices<ViewTemplateRegistration>().Where(item => item.ViewModelType == typeof(BaseControlViewModel)).ToArray();
        Check(templates.Any(item => item.View == ViewKind.MainView && item.Template.LoadContent() is BaseControlDocumentView), "main template registration");
        Check(templates.Any(item => item.View == ViewKind.DetailsView && item.Template.LoadContent() is BaseControlDocumentDetails), "details template registration");
        int dirty = 0;
        node.DocumentDataChanged += (_, _) => dirty++;
        node.Title = "Saved"; node.Width = 200; node.Height = 100; node.KeepAspectRatio = true;
        node.BackgroundColor = Colors.Teal; node.BorderCornerRadius = 8; node.IsSelected = true;
        Check(dirty == 7, "edits mark document dirty");
        var saved = node.SaveDocumentData();
        var restored = (BaseControlViewModel)option.Create();
        restored.LoadDocumentData(saved);
        Check(restored.Title == "Saved" && restored.Width == 200 && restored.Height == 100 && restored.KeepAspectRatio && restored.BackgroundColor == Colors.Teal && restored.BorderCornerRadius == 8 && restored.IsSelected, "settings round trip");
        var path = System.IO.Path.GetTempFileName();
        try
        {
            documentService.Save([node], path, false);
            var loaded = (BaseControlViewModel)documentService.Load(path).Items.Single();
            Check(loaded.SaveDocumentData().GetRawText() == saved.GetRawText(), "document save and load preserve settings");
        }
        finally { System.IO.File.Delete(path); }
        var copy = (BaseControlViewModel)node.Copy();
        Check(copy.SaveDocumentData().GetRawText() == saved.GetRawText() && copy.Name == node.Name && !ReferenceEquals(copy, node), "copy preserves settings");
        var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject();
        invalid["BorderWidth"] = -1;
        try { restored.LoadDocumentData(JsonSerializer.SerializeToElement(invalid)); throw new Exception("invalid settings accepted"); }
        catch (System.IO.InvalidDataException) { }
        Check(restored.SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid settings leave node unchanged");
        var defaults = (BaseControlViewModel)option.Create();
        defaults.LoadDocumentData(defaults.SaveDocumentData());
        Check(double.IsNaN(defaults.Width) && double.IsNaN(defaults.Height), "automatic dimensions persist");
    }
}
