namespace Controls.UI;

/// <summary>Scalar kinds supported by <see cref="PropertyValueSelector"/>.</summary>
public enum VariabeleValueKind
{
    /// <summary>A finite Double or an Integer property; a finite floating-point literal.</summary>
    Number,
    /// <summary>A 32-bit Integer.</summary>
    Integer,
    /// <summary>A finite Double.</summary>
    Double,
    /// <summary>A Boolean value.</summary>
    Boolean,
    /// <summary>A String value.</summary>
    String,
    /// <summary>A DateTime value.</summary>
    DateTime,
    /// <summary>A TimeSpan value.</summary>
    TimeSpan,
    /// <summary>A System.Drawing.Color value.</summary>
    Color,
    /// <summary>A Boolean, Integer or Double property with a numeric direct value.</summary>
    NumberOrBoolean,
    /// <summary>A Color or WPF Brush property, with a color direct value.</summary>
    ColorOrBrush
}
