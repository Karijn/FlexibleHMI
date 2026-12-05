using System.Globalization;
using System.Text;
using VariabeleManager.Interfaces;

namespace FormattedTextControl;

/// <summary>Expands <c>{variable}</c> and <c>{variable:format}</c> placeholders; <c>{{</c> and <c>}}</c> are literal braces.</summary>
public static class TextTemplate
{
    private abstract record Part;
    private sealed record Literal(string Text) : Part;
    private sealed record Placeholder(string Name, string? Format) : Part;

    public sealed record Result(string Text, IReadOnlyList<string> Names, IReadOnlyList<string> Problems);

    private static readonly Type[] FallbackTypes =
        [typeof(double), typeof(int), typeof(long), typeof(float), typeof(decimal), typeof(bool), typeof(string), typeof(DateTime), typeof(TimeSpan), typeof(uint), typeof(short), typeof(byte), typeof(System.Drawing.Color)];

    /// <summary>Lists the variable names used by a template.</summary>
    public static IReadOnlyList<string> GetNames(string? template) => Parse(template, out _).OfType<Placeholder>().Select(p => p.Name).Distinct(StringComparer.Ordinal).ToArray();

    public static Result Expand(string? template, IVariableHandler variables, IFormatProvider? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        var parts = Parse(template, out var problems);
        var text = new StringBuilder();
        var names = new List<string>();
        foreach (var part in parts)
        {
            if (part is Literal literal) { text.Append(literal.Text); continue; }
            var placeholder = (Placeholder)part;
            if (!names.Contains(placeholder.Name)) names.Add(placeholder.Name);
            if (!TryGetValue(variables, placeholder.Name, out var value))
            {
                text.Append('?');
                problems.Add($"Variable '{placeholder.Name}' is unavailable.");
                continue;
            }
            try { text.Append(value is IFormattable formattable && !string.IsNullOrEmpty(placeholder.Format) ? formattable.ToString(placeholder.Format, culture) : Convert.ToString(value, culture)); }
            catch (FormatException)
            {
                text.Append('?');
                problems.Add($"Format '{placeholder.Format}' is invalid for variable '{placeholder.Name}'.");
            }
        }
        return new Result(text.ToString(), names, problems.Distinct(StringComparer.Ordinal).ToArray());
    }

    private static bool TryGetValue(IVariableHandler variables, string name, out object? value)
    {
        if (VariabeleBinding.TryGet<object>(variables, name, out value) && value is not null) return true;
        foreach (var type in FallbackTypes)
        {
            var method = typeof(VariabeleBinding).GetMethod(nameof(VariabeleBinding.TryGet))!.MakeGenericMethod(type);
            var args = new object?[] { variables, name, null };
            if ((bool)method.Invoke(null, args)! && args[2] is not null) { value = args[2]; return true; }
        }
        value = null;
        return false;
    }

    private static List<Part> Parse(string? template, out List<string> problems)
    {
        problems = [];
        var parts = new List<Part>();
        var literal = new StringBuilder();
        void Flush() { if (literal.Length > 0) { parts.Add(new Literal(literal.ToString())); literal.Clear(); } }
        template ??= "";
        for (int i = 0; i < template.Length; i++)
        {
            char c = template[i];
            if (c == '{' && i + 1 < template.Length && template[i + 1] == '{') { literal.Append('{'); i++; }
            else if (c == '}' && i + 1 < template.Length && template[i + 1] == '}') { literal.Append('}'); i++; }
            else if (c == '{')
            {
                int end = template.IndexOf('}', i + 1);
                if (end < 0) { problems.Add("A '{' has no closing '}'."); literal.Append(template, i, template.Length - i); break; }
                var body = template.Substring(i + 1, end - i - 1);
                int colon = body.IndexOf(':');
                var name = (colon < 0 ? body : body[..colon]).Trim();
                if (name.Length == 0) { problems.Add("A placeholder has no variable name."); literal.Append(template, i, end - i + 1); }
                else { Flush(); parts.Add(new Placeholder(name, colon < 0 ? null : body[(colon + 1)..])); }
                i = end;
            }
            else literal.Append(c);
        }
        Flush();
        return parts;
    }
}
