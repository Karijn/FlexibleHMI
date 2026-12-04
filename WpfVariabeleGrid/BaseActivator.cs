namespace WpfVariabeleGrid;
/// <summary>
/// Creates variabele-grid model and editor instances, including grid-specific model types.
/// </summary>
public class BaseActivator : IActivator
{
    /// <inheritdoc/>
    public virtual object? CreateInstance(Type type, params object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (type == typeof(Utilities.DynamicObject))
            return new Utilities.DynamicObject();

        if (type == typeof(VariabeleGridVariabele))
        {
            ArgumentNullException.ThrowIfNull(args);
            if (args.Length == 0)
                throw new ArgumentException(null, nameof(args));

            if (args[0] is not VariabeleGridDataProvider provider)
                throw new ArgumentException(null, nameof(args));

            return new VariabeleGridVariabele(provider);
        }

        return Activator.CreateInstance(type, args);
    }
    /// <inheritdoc/>
    public T? CreateInstance<T>(params object?[]? args)
    {
        if (typeof(T) == typeof(Utilities.DynamicObject))
            return (T)(object)new Utilities.DynamicObject();

        if (typeof(T) == typeof(VariabeleGridVariabele))
        {
            ArgumentNullException.ThrowIfNull(args);
            if (args.Length == 0)
                throw new ArgumentException(null, nameof(args));

            if (args[0] is not VariabeleGridDataProvider provider)
                throw new ArgumentException(null, nameof(args));

            return (T)(object)new VariabeleGridVariabele(provider);
        }

        return (T?)Activator.CreateInstance(typeof(T), args);
    }
}
