namespace FlexibleHMI.Interfaces;

/// <summary>Identifies the document item represented by a view's intermediate data context.</summary>
public interface IDocumentSelectionTarget
{
    /// <summary>Gets the item to select when the represented view is clicked.</summary>
    TreeItemNode SelectionTarget { get; }
}
