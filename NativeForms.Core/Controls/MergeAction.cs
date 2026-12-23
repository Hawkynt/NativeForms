namespace Hawkynt.NativeForms;

/// <summary>What <see cref="ToolStripManager.Merge(IToolStrip, IToolStrip)"/> does with an item of the source strip.</summary>
public enum MergeAction {
  /// <summary>Appends the item to the end of the target's items.</summary>
  Append = 0,

  /// <summary>Inserts the item at its <see cref="ToolStripItem.MergeIndex"/> in the target; an item with no
  /// index (-1) is left where it is.</summary>
  Insert = 1,

  /// <summary>Replaces the target item that matches it (same text, or the one at its merge index).</summary>
  Replace = 2,

  /// <summary>Removes the target item that matches it.</summary>
  Remove = 3,

  /// <summary>Moves nothing itself, but merges its drop-down items into those of the target item that
  /// matches it — the way a child window's File menu adds entries to the parent's.</summary>
  MatchOnly = 4,
}
