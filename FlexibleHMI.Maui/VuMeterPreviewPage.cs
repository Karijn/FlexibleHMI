using FlexibleHMI.DocumentModel;
using VariabeleManager.Interfaces;
using VuMeter.Maui;

namespace FlexibleHMI.Maui;

/// <summary>Shows live levels from a saved VU meter.</summary>
public sealed class VuMeterPreviewPage : ContentPage
{
    public VuMeterPreviewPage(string title, VuMeterModel model, IVariableHandler variables)
    {
        Title = title;
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(variables);
        var control = new VuMeterControl(model, variables) { WidthRequest = 300 };
        var close = new Button { Text = "Close preview" };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 16, Spacing = 8, Children =
        {
            close,
            new Label { Text = "Live VU meter control. Editing saved settings and Brush-valued bindings are not supported yet." },
            control
        } } };
    }
}
