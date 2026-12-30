namespace Hawkynt.NativeForms;

/// <summary>
/// The application-wide side of the strips: the renderer the strips in
/// <see cref="ToolStripRenderMode.ManagerRenderMode"/> paint with, and menu merging — a child window's
/// strip merged into its parent's (an MDI child's menu into the main menu bar, a plug-in's tool strip into
/// the host's) and the merge taken back again.
/// </summary>
/// <remarks>
/// Merging follows Windows Forms (<c>ToolStripManager.Merge</c>/<c>RevertMerge</c>, MIT-licensed
/// dotnet/winforms) item for item: each source item's <see cref="ToolStripItem.MergeAction"/> and
/// <see cref="ToolStripItem.MergeIndex"/> decide what happens to it, matching compares captions ignoring
/// case and falls back to the merge index, <see cref="MergeAction.MatchOnly"/> recurses into drop-downs, and
/// every move is recorded on the target so <see cref="RevertMerge(IToolStrip)"/> undoes it in reverse.
/// Items move: while merged, the source strip no longer holds them.
/// </remarks>
public static partial class ToolStripManager {
  /// <summary>The renderer strips in <see cref="ToolStripRenderMode.ManagerRenderMode"/> paint with.
  /// Defaults to the <see cref="ToolStripProfessionalRenderer"/>; assigning <see langword="null"/> goes back
  /// to it. Strips pick a new renderer up on their next paint.</summary>
  public static ToolStripRenderer Renderer {
    get => field ??= ProfessionalLook;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      RendererChanged?.Invoke(null, EventArgs.Empty);
    }
  }

  /// <summary>
  /// The stock renderer <see cref="Renderer"/> is, by name: <see cref="ToolStripRenderMode.Professional"/>
  /// (the default) or <see cref="ToolStripRenderMode.System"/>; <see cref="ToolStripRenderMode.Custom"/>
  /// while an application renderer is assigned.
  /// </summary>
  /// <exception cref="NotSupportedException">The value is <see cref="ToolStripRenderMode.Custom"/> or
  /// <see cref="ToolStripRenderMode.ManagerRenderMode"/>.</exception>
  public static ToolStripRenderMode RenderMode {
    get => Renderer switch {
      ToolStripProfessionalRenderer when ReferenceEquals(Renderer, ProfessionalLook) => ToolStripRenderMode.Professional,
      ToolStripSystemRenderer when ReferenceEquals(Renderer, SystemLook) => ToolStripRenderMode.System,
      _ => ToolStripRenderMode.Custom,
    };
    set => Renderer = value switch {
      ToolStripRenderMode.Professional => ProfessionalLook,
      ToolStripRenderMode.System => SystemLook,
      _ => throw new NotSupportedException("The manager's RenderMode is Professional or System; assign Renderer for anything else."),
    };
  }

  /// <summary>
  /// Whether the strips paint in the platform's current look. Always on in NativeForms, where every renderer takes its
  /// colours from the theme; turning it off is kept and raises <see cref="RendererChanged"/>, as in Windows Forms, but
  /// changes no colour. Defaults to <see langword="true"/>.
  /// </summary>
  public static bool VisualStylesEnabled {
    get;
    set {
      if (field == value)
        return;

      field = value;
      RendererChanged?.Invoke(null, EventArgs.Empty);
    }
  } = true;

  /// <summary>The strip named <paramref name="toolStripName"/> on an open form (its <see cref="Control.Name"/>), or
  /// <see langword="null"/>; the first one in the order the forms opened and their controls were added.</summary>
  public static ToolStripBase? FindToolStrip(string toolStripName) {
    ArgumentNullException.ThrowIfNull(toolStripName);
    foreach (var form in Form.OpenWindows())
      if (Find(form, toolStripName) is { } strip)
        return strip;

    return null;

    static ToolStripBase? Find(Control parent, string name) {
      foreach (var child in parent.Controls) {
        if (child is ToolStripBase strip && strip.Name == name)
          return strip;
        if (child.HasChildren && Find(child, name) is { } inner)
          return inner;
      }

      return null;
    }
  }

  /// <summary>Merges <paramref name="sourceToolStrip"/> into the strip <see cref="FindToolStrip"/> finds under
  /// <paramref name="targetName"/>; <see langword="false"/> when there is none or the merge is not allowed.</summary>
  public static bool Merge(IToolStrip sourceToolStrip, string targetName) {
    ArgumentNullException.ThrowIfNull(sourceToolStrip);
    return FindToolStrip(targetName) is { } target && Merge(sourceToolStrip, target);
  }

  /// <summary>Undoes every merge into the strip <see cref="FindToolStrip"/> finds under <paramref name="targetName"/>;
  /// <see langword="false"/> when there is none or nothing was merged.</summary>
  public static bool RevertMerge(string targetName) => FindToolStrip(targetName) is { } target && RevertMerge(target);

  /// <summary>
  /// Whether <paramref name="shortcut"/> can be a menu shortcut, by Windows Forms' rule: Delete, Insert and the function
  /// keys alone, or any other key with Control or Alt (Shift alone is not enough); a modifier key is never one.
  /// </summary>
  public static bool IsValidShortcut(Keys shortcut) {
    var keyCode = shortcut & Keys.KeyCode;
    var modifiers = shortcut & Keys.Modifiers;
    if (shortcut == Keys.None)
      return false;
    if (keyCode is Keys.Delete or Keys.Insert || keyCode is >= Keys.F1 and <= Keys.F24)
      return true;
    if (keyCode == Keys.None || modifiers == Keys.None)
      return false;

    return keyCode is not (Keys.Menu or Keys.ControlKey or Keys.ShiftKey) && modifiers != Keys.Shift;
  }

  /// <summary>Whether a menu item on a strip of an open form, or in one of its drop-downs, has
  /// <paramref name="shortcut"/> as its <see cref="ToolStripMenuItem.ShortcutKeys"/>.</summary>
  public static bool IsShortcutDefined(Keys shortcut) {
    if (shortcut == Keys.None)
      return false;

    foreach (var form in Form.OpenWindows())
      if (Defines(form, shortcut))
        return true;

    return false;

    static bool Defines(Control parent, Keys shortcut) {
      foreach (var child in parent.Controls) {
        if (child is ToolStripBase strip && InItems(strip.Items, shortcut))
          return true;
        if (child.HasChildren && Defines(child, shortcut))
          return true;
      }

      return false;
    }

    static bool InItems(ToolStripItemCollection items, Keys shortcut) {
      for (var i = 0; i < items.Count; ++i)
        if (items[i] is ToolStripMenuItem { ShortcutKeys: var keys } menu && (keys == shortcut || (menu.HasDropDownItems && InItems(menu.DropDownItems, shortcut))))
          return true;
        else if (items[i] is ToolStripDropDownItem { HasDropDownItems: true } dropDown && InItems(dropDown.DropDownItems, shortcut))
          return true;

      return false;
    }
  }

  /// <summary>Raised after <see cref="Renderer"/> changed.</summary>
  public static event EventHandler? RendererChanged;

  /// <summary>The shared stock renderers, made on first use.</summary>
  private static ToolStripProfessionalRenderer ProfessionalLook => field ??= new();

  private static ToolStripSystemRenderer SystemLook => field ??= new();

  /// <summary>The renderer a strip in <paramref name="mode"/> paints with.</summary>
  internal static ToolStripRenderer RendererFor(ToolStripRenderMode mode) => mode switch {
    ToolStripRenderMode.System => SystemLook,
    ToolStripRenderMode.Professional => ProfessionalLook,
    _ => Renderer,
  };

  // --- Merging ---------------------------------------------------------------------------------

  /// <summary>One move a merge made, kept so <see cref="RevertMerge(IToolStrip)"/> can undo it.</summary>
  internal sealed class MergeRecord(IToolStrip source) {
    /// <summary>The strip that was merged in.</summary>
    public IToolStrip Source { get; } = source;

    /// <summary>The moves, in the order they were made.</summary>
    public List<Move> Moves { get; } = [];
  }

  /// <summary>
  /// One undoable step: <see cref="Inserted"/> moved <see cref="Item"/> into <see cref="Collection"/> at
  /// <see cref="Index"/> from <see cref="Previous"/> at <see cref="PreviousIndex"/>; otherwise the merge
  /// removed it from <see cref="Collection"/> at <see cref="Index"/>.
  /// </summary>
  internal readonly record struct Move(bool Inserted, ToolStripItem Item, ToolStripItemCollection Collection, int Index, ToolStripItemCollection? Previous, int PreviousIndex);

  /// <summary>
  /// Merges the items of <paramref name="source"/> into <paramref name="target"/>, each as its
  /// <see cref="ToolStripItem.MergeAction"/> says. Nothing happens unless both strips allow merging and one
  /// is the kind of the other (a menu bar into a menu bar, a tool strip into a tool strip).
  /// </summary>
  /// <returns>Whether anything was merged.</returns>
  /// <exception cref="ArgumentException">Both are the same strip.</exception>
  public static bool Merge(IToolStrip source, IToolStrip target) {
    ArgumentNullException.ThrowIfNull(source);
    ArgumentNullException.ThrowIfNull(target);
    if (ReferenceEquals(source, target))
      throw new ArgumentException("A strip cannot be merged into itself.", nameof(target));

    if (!source.AllowMerge || !target.AllowMerge || !(source.GetType().IsInstanceOfType(target) || target.GetType().IsInstanceOfType(source)))
      return false;

    var record = new MergeRecord(source);
    MergeItems(source.Items, target.Items, record.Moves);
    if (record.Moves.Count == 0)
      return false;

    (target.MergeHistory ??= []).Add(record);
    return true;
  }

  /// <summary>Takes back every merge made into <paramref name="target"/>.</summary>
  /// <returns>Whether anything was taken back.</returns>
  public static bool RevertMerge(IToolStrip target) => Revert(target, null);

  /// <summary>
  /// Takes back the merge of <paramref name="source"/> into <paramref name="target"/>. Merges made after it
  /// are taken back first and then applied again, so the rest stays merged.
  /// </summary>
  /// <returns>Whether <paramref name="source"/> was merged into <paramref name="target"/>.</returns>
  /// <exception cref="ArgumentException">Both are the same strip.</exception>
  public static bool RevertMerge(IToolStrip target, IToolStrip source) {
    ArgumentNullException.ThrowIfNull(source);
    return Revert(target, source);
  }

  private static bool Revert(IToolStrip target, IToolStrip? source) {
    ArgumentNullException.ThrowIfNull(target);
    if (ReferenceEquals(source, target))
      throw new ArgumentException("A strip cannot be merged into itself.", nameof(source));

    var history = target.MergeHistory;
    if (history is null || history.Count == 0)
      return false;
    if (source is not null && !history.Exists(r => ReferenceEquals(r.Source, source)))
      return false;

    var reapply = new Stack<IToolStrip>();
    var found = false;
    while (history.Count > 0 && !found) {
      var record = history[^1];
      history.RemoveAt(history.Count - 1);
      if (ReferenceEquals(record.Source, source))
        found = true;
      else if (source is not null)
        reapply.Push(record.Source);

      for (var i = record.Moves.Count - 1; i >= 0; --i) {
        var move = record.Moves[i];
        if (move.Inserted) {
          move.Collection.Remove(move.Item);
          var previous = move.Previous!;
          previous.MoveIn(move.Item, Math.Min(move.PreviousIndex, previous.Count));
        } else
          move.Collection.MoveIn(move.Item, Math.Min(move.Index, move.Collection.Count));
      }
    }

    while (reapply.Count > 0)
      Merge(reapply.Pop(), target);

    return true;
  }

  /// <summary>
  /// Merges every item of <paramref name="source"/> into <paramref name="target"/>. Merging an item can take
  /// it out of <paramref name="source"/>, so the walk stays on an index until nothing more leaves it.
  /// </summary>
  private static void MergeItems(ToolStripItemCollection source, ToolStripItemCollection target, List<Move> moves) {
    var count = source.Count;
    var last = count;
    for (int i = 0, look = 0; i < count && look < source.Count; ++i) {
      MergeItem(source[look], target, moves);
      var merged = last - source.Count;
      look = merged > 0 ? look : look + 1;
      last = source.Count;
    }
  }

  private static void MergeItem(ToolStripItem item, ToolStripItemCollection target, List<Move> moves) {
    switch (item.MergeAction) {
      case MergeAction.MatchOnly or MergeAction.Replace or MergeAction.Remove: {
        if (FindMatch(item, target) is not { } match)
          return;

        if (item.MergeAction == MergeAction.MatchOnly) {
          if (match is ToolStripDropDownItem into && item is ToolStripDropDownItem { HasDropDownItems: true } from)
            MergeItems(from.DropDownItems, into.DropDownItems, moves);
          return;
        }

        var index = target.IndexOf(match);
        target.RemoveAt(index);
        moves.Add(new(false, match, target, index, null, -1));
        if (item.MergeAction == MergeAction.Replace)
          MoveInto(item, target, index, moves);
        return;
      }

      case MergeAction.Insert:
        if (item.MergeIndex > -1)
          MoveInto(item, target, Math.Min(target.Count, item.MergeIndex), moves);
        return;

      default:
        MoveInto(item, target, -1, moves);
        return;
    }
  }

  /// <summary>Moves <paramref name="item"/> into <paramref name="target"/> at <paramref name="index"/> (the end for -1) and records the move.</summary>
  private static void MoveInto(ToolStripItem item, ToolStripItemCollection target, int index, List<Move> moves) {
    var previous = item.Collection;
    var previousIndex = previous?.IndexOf(item) ?? -1;
    var landed = target.MoveIn(item, index);
    if (previous is not null)
      moves.Add(new(true, item, target, landed, previous, previousIndex));
  }

  /// <summary>The target item <paramref name="item"/> matches: the first with the same caption (ignoring
  /// case), else the one at its <see cref="ToolStripItem.MergeIndex"/>, else none.</summary>
  private static ToolStripItem? FindMatch(ToolStripItem item, ToolStripItemCollection target) {
    for (var i = 0; i < target.Count; ++i)
      if (string.Equals(item.Text, target[i].Text, StringComparison.InvariantCultureIgnoreCase))
        return target[i];

    return item.MergeIndex > -1 && item.MergeIndex < target.Count ? target[item.MergeIndex] : null;
  }
}
