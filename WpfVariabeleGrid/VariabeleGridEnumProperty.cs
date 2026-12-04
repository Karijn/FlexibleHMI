namespace WpfVariabeleGrid;
/// <summary>
/// Represents an enum-valued variabele and its selected enum-member metadata.
/// </summary>
public class VariabeleGridEnumProperty(VariabeleGridDataProvider provider) : VariabeleGridVariabele(provider)
{
    /// <summary>
    /// Gets the enum attributes.
    /// </summary>
    public virtual Utilities.DynamicObject EnumAttributes { get; } = provider.CreateDynamicObject() ?? throw new NotSupportedException();
    /// <inheritdoc/>
    public override void OnValueChanged()
    {
        base.OnValueChanged();
        EnumAttributes.Properties.Clear();
        if (PropertyType != null)
        {
            foreach (var fi in PropertyType.GetFields(BindingFlags.Static | BindingFlags.Public))
            {
                if (fi.Name.Equals(string.Format("{0}", base.Value)))
                {
                    VariabeleGridDataProvider.AddDynamicProperties(fi.GetCustomAttributes<VariabeleGridAttribute>(), EnumAttributes);
                }
            }
        }
    }
}