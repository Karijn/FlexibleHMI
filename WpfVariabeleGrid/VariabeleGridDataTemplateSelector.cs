namespace WpfVariabeleGrid;

/// <summary>
/// Selects a data template for a variabele-grid item from registered templates.
/// </summary>
[ContentProperty("DataTemplates")]
public class VariabeleGridDataTemplateSelector : DataTemplateSelector
{
    /// <summary>
    /// Gets the templates available to the selector.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
    public ObservableCollection<VariabeleGridDataTemplate> DataTemplates { get; } = [];
    /// <summary>
    /// Gets the property grid associated with the selector, when available.
    /// </summary>
    public VariabeleGrid? PropertyGrid { get; private set; }

    /// <summary>
    /// Determines whether the template metadata matches the property before type matching.
    /// </summary>
    protected virtual bool Filter(VariabeleGridDataTemplate template, VariabeleGridVariabele property)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(property);

        if (template.IsCollection.HasValue && template.IsCollection.Value != property.IsCollection)
            return true;

        if (template.IsCollectionItemValueType.HasValue && template.IsCollectionItemValueType.Value != property.IsCollectionItemValueType)
            return true;

        if (template.IsValueType.HasValue && template.IsValueType.Value != property.IsValueType)
            return true;

        if (template.IsReadOnly.HasValue && template.IsReadOnly.Value != property.IsReadOnly)
            return true;

        if (template.IsError.HasValue && template.IsError.Value != property.IsError)
            return true;

        if (template.IsValid.HasValue && template.IsValid.Value != property.HasNoError)
            return true;

        if (template.IsFlagsEnum.HasValue && template.IsFlagsEnum.Value != property.IsFlagsEnum)
            return true;

        if (template.Category != null && !property.Category.EqualsIgnoreCase(template.Category))
            return true;

        if (template.Name != null && !property.Name.EqualsIgnoreCase(template.Name))
            return true;

        return false;
    }
    /// <summary>
    /// Determines whether a registered template applies to the supplied property type.
    /// </summary>
    public virtual bool IsAssignableFrom(Type type, Type propertyType, VariabeleGridDataTemplate template, VariabeleGridVariabele property)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(propertyType);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(property);

        if (type.IsAssignableFrom(propertyType))
        {
            if (!type.IsNullable() || propertyType.IsNullable())
                return true;
        }

        if (type == VariabeleGridDataTemplate.NullableEnumType)
        {
            VariabeleGridVariabele.IsEnumOrNullableEnum(propertyType, out _, out var nullable);
            if (nullable)
                return true;
        }

        var options = VariabeleGridOptionsAttribute.FromProperty(property);
        if (options != null)
        {
            if ((type.IsEnum || type == typeof(Enum)) && options.IsEnum)
            {
                if (!options.IsFlagsEnum)
                    return true;

                if (Extensions.IsFlagsEnum(type))
                    return true;

                if (template.IsFlagsEnum.HasValue && template.IsFlagsEnum.Value)
                    return true;
            }
        }

        return false;
    }
    /// <inheritdoc/>
    public override DataTemplate? SelectTemplate(object item, DependencyObject container)
    {
        ArgumentNullException.ThrowIfNull(container);

        if (item is not VariabeleGridVariabele property)
            return base.SelectTemplate(item, container);

        var propTemplate = VariabeleGridOptionsAttribute.SelectTemplate(property, item, container);
        if (propTemplate != null)
            return propTemplate;

        PropertyGrid ??= container.GetVisualSelfOrParent<VariabeleGrid>();
        if (PropertyGrid != null && PropertyGrid.ValueEditorTemplateSelector != null && PropertyGrid.ValueEditorTemplateSelector != this)
        {
            var template = PropertyGrid.ValueEditorTemplateSelector.SelectTemplate(item, container);
            if (template != null)
                return template;
        }

        foreach (var template in DataTemplates)
        {
            if (Filter(template, property))
                continue;

            if (template.IsCollection.HasValue && template.IsCollection.Value)
            {
                if (string.IsNullOrWhiteSpace(template.CollectionItemPropertyType) && template.DataTemplate != null)
                    return template.DataTemplate;

                if (property.CollectionItemPropertyType != null)
                {
                    foreach (var type in template.ResolvedCollectionItemPropertyTypes)
                    {
                        if (IsAssignableFrom(type, property.CollectionItemPropertyType, template, property))
                            return template.DataTemplate;
                    }
                }
            }
            else
            {
                if (string.IsNullOrWhiteSpace(template.PropertyType) && template.DataTemplate != null)
                    return template.DataTemplate;

                foreach (var type in template.ResolvedPropertyTypes)
                {
                    if (property.PropertyType != null && IsAssignableFrom(type, property.PropertyType, template, property))
                        return template.DataTemplate;
                }
            }
        }
        return base.SelectTemplate(item, container);
    }
}
