namespace FlexibleHMI.Interfaces;

/// <summary>Describes a variabele reference and its role in a document item.</summary>
public sealed record VariabeleReference(string PropertyName, string Location)
{
    /// <summary>Gets the top-level property containing this reference, when resolved by its provider.</summary>
    public string? RootPropertyName { get; init; }

    /// <summary>Creates references for nonempty property names.</summary>
    public static IEnumerable<VariabeleReference> From(params (string? Name, string Location)[] references) =>
        references.Where(reference => !string.IsNullOrWhiteSpace(reference.Name))
            .Select(reference => new VariabeleReference(reference.Name!.Trim(), reference.Location));

    /// <summary>Annotates references with their resolved containing property.</summary>
    public static IEnumerable<VariabeleReference> WithRoots(IEnumerable<VariabeleReference> references, Func<string, string?> resolveRoot) =>
        references.Select(reference => reference with { RootPropertyName = resolveRoot(reference.PropertyName) });
}
