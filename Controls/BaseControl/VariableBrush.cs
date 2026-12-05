using System.Windows.Media;
using VariabeleManager.Interfaces;

namespace Controls.UI;

/// <summary>Resolves a brush variable as a thread-safe frozen snapshot.</summary>
public static class VariableBrush
{
    public static bool TryGet(IVariableHandler variables, string name, out Brush? brush)
    {
        brush = null;
        if (!VariabeleBinding.TryGet<Brush>(variables, name, out var value) || value is null || !value.CheckAccess()) return false;
        if (value.IsFrozen) { brush = value; return true; }
        if (!value.CanFreeze) return false;
        brush = value.CloneCurrentValue();
        brush.Freeze();
        return true;
    }
}
