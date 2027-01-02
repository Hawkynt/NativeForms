namespace Hawkynt.NativeForms;

/// <summary>
/// Anything that hosts a strip of items: the bars (<see cref="ToolStrip"/>, <see cref="MenuStrip"/>,
/// <see cref="StatusStrip"/>) and the drop-downs (<see cref="ToolStripDropDown"/>, <see cref="ContextMenuStrip"/>).
/// It is what <see cref="ToolStripItem.Owner"/> answers and what <see cref="ToolStripManager.Merge(IToolStrip, IToolStrip)"/>
/// merges, so a child window's menu bar merges into its parent's whatever kind of strip either is.
/// </summary>
public interface IToolStrip {
  /// <summary>The hosted items.</summary>
  ToolStripItemCollection Items { get; }

  /// <summary>Whether <see cref="ToolStripManager.Merge(IToolStrip, IToolStrip)"/> may merge this strip,
  /// as source or as target.</summary>
  bool AllowMerge { get; }

  /// <summary>The renderer the strip paints with, or a drop-down takes its colours from.</summary>
  ToolStripRenderer Renderer { get; set; }

  /// <summary>Which renderer <see cref="Renderer"/> is, by name.</summary>
  ToolStripRenderMode RenderMode { get; set; }

  /// <summary>Called after <paramref name="item"/> joined <see cref="Items"/>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  internal void OnItemAdded(ToolStripItem item) { }
#else
  internal void OnItemAdded(ToolStripItem item);
#endif

  /// <summary>Called after <paramref name="item"/> left <see cref="Items"/>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  internal void OnItemRemoved(ToolStripItem item) { }
#else
  internal void OnItemRemoved(ToolStripItem item);
#endif

  /// <summary>The item <see cref="ToolStripItemCollection.Add(string?, Drawing.IImage?, EventHandler?)"/> creates here.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  internal ToolStripItem CreateDefaultItem(string? text, Drawing.IImage? image, EventHandler? onClick) => ToolStripItemFactory.CreateButtonItem(text, image, onClick);
#else
  internal ToolStripItem CreateDefaultItem(string? text, Drawing.IImage? image, EventHandler? onClick);
#endif

  /// <summary>The merges applied to this strip as a target, newest last; created on the first merge.</summary>
  internal List<ToolStripManager.MergeRecord>? MergeHistory { get; set; }
}

/// <summary>The items a strip makes from a text, an image and a handler.</summary>
internal static class ToolStripItemFactory {
  /// <summary>The default item of a tool strip: a <see cref="ToolStripButton"/>, or a separator for <c>"-"</c>.</summary>
  internal static ToolStripItem CreateButtonItem(string? text, Drawing.IImage? image, EventHandler? onClick)
    => text == "-" ? new ToolStripSeparator() : new ToolStripButton(text, image, onClick);

  /// <summary>The default item of a menu: a <see cref="ToolStripMenuItem"/>, or a separator for <c>"-"</c>.</summary>
  internal static ToolStripItem CreateMenuItem(string? text, Drawing.IImage? image, EventHandler? onClick)
    => text == "-" ? new ToolStripSeparator() : new ToolStripMenuItem(text, image, onClick);
}
