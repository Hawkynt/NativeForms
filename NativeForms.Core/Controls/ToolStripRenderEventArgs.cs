using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>Which way a <see cref="ToolStripRenderer"/> arrow points.</summary>
public enum ArrowDirection {
  /// <summary>Left.</summary>
  Left = 0,

  /// <summary>Up.</summary>
  Up = 1,

  /// <summary>Right.</summary>
  Right = 16,

  /// <summary>Down.</summary>
  Down = 17,
}

/// <summary>Which way a strip's grip runs.</summary>
public enum ToolStripGripDisplayStyle {
  /// <summary>Across a vertical strip.</summary>
  Horizontal = 0,

  /// <summary>Down a horizontal strip.</summary>
  Vertical = 1,
}

/// <summary>
/// What a <see cref="ToolStripRenderer"/> paints a strip-wide part with. A strip hands the same instance to
/// every call of a paint pass and refills it in between, so painting allocates nothing; a renderer reads
/// it during the call and keeps no reference to it.
/// </summary>
public class ToolStripRenderEventArgs : EventArgs {
  internal ToolStripRenderEventArgs() { }

  /// <summary>Where to paint, in the strip's coordinates.</summary>
  public IGraphics Graphics { get; internal set; } = null!;

  /// <summary>The theme the strip paints in; renderers take their colours from it.</summary>
  public ITheme Theme { get; internal set; } = null!;

  /// <summary>The strip being painted.</summary>
  public ToolStripBase ToolStrip { get; internal set; } = null!;

  /// <summary>The area to paint.</summary>
  public Rectangle AffectedBounds { get; internal set; }

  /// <summary>The strip's background colour.</summary>
  public Color BackColor { get; internal set; }
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints a strip's grip with.</summary>
public sealed class ToolStripGripRenderEventArgs : ToolStripRenderEventArgs {
  internal ToolStripGripRenderEventArgs() { }

  /// <summary>The grip's box.</summary>
  public Rectangle GripBounds { get; internal set; }

  /// <summary>Which way the grip runs.</summary>
  public ToolStripGripDisplayStyle GripDisplayStyle { get; internal set; }

  /// <summary>Whether the strip shows its grip.</summary>
  public ToolStripGripStyle GripStyle { get; internal set; }
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints one item's part with.</summary>
public class ToolStripItemRenderEventArgs : EventArgs {
  internal ToolStripItemRenderEventArgs() { }

  /// <summary>Where to paint, in the strip's coordinates.</summary>
  public IGraphics Graphics { get; internal set; } = null!;

  /// <summary>The theme the strip paints in.</summary>
  public ITheme Theme { get; internal set; } = null!;

  /// <summary>The item being painted; <see langword="null"/> for the overflow button, which is not an item here.</summary>
  public ToolStripItem? Item { get; internal set; }

  /// <summary>The strip the item is on.</summary>
  public ToolStripBase ToolStrip { get; internal set; } = null!;

  /// <summary>The item's slot, in the strip's coordinates.</summary>
  public Rectangle ItemBounds { get; internal set; }

  /// <summary>Whether the item is the highlighted one (under the pointer).</summary>
  public bool Selected { get; internal set; }

  /// <summary>Whether the item is being pressed.</summary>
  public bool Pressed { get; internal set; }

  /// <summary>Whether the item shows as checked (a toggled button).</summary>
  public bool Checked { get; internal set; }

  /// <summary>Whether the item reacts to the user.</summary>
  public bool Enabled { get; internal set; }
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints an item's caption with.</summary>
public sealed class ToolStripItemTextRenderEventArgs : ToolStripItemRenderEventArgs {
  internal ToolStripItemTextRenderEventArgs() { }

  /// <summary>The caption, without its mnemonic marker.</summary>
  public string Text { get; internal set; } = string.Empty;

  /// <summary>The caption's colour.</summary>
  public Color TextColor { get; set; }

  /// <summary>The caption's font.</summary>
  public Font TextFont { get; internal set; }

  /// <summary>The caption's box.</summary>
  public Rectangle TextRectangle { get; internal set; }

  /// <summary>Which way the caption runs.</summary>
  public ToolStripTextDirection TextDirection { get; internal set; } = ToolStripTextDirection.Horizontal;
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints an item's image with.</summary>
public sealed class ToolStripItemImageRenderEventArgs : ToolStripItemRenderEventArgs {
  internal ToolStripItemImageRenderEventArgs() { }

  /// <summary>The image, already resolved for the item's state.</summary>
  public IImage Image { get; internal set; } = null!;

  /// <summary>The image's box.</summary>
  public Rectangle ImageRectangle { get; internal set; }
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints a separator with.</summary>
public sealed class ToolStripSeparatorRenderEventArgs : ToolStripItemRenderEventArgs {
  internal ToolStripSeparatorRenderEventArgs() { }

  /// <summary>Whether the separator line runs vertically (between items of a horizontal strip).</summary>
  public bool Vertical { get; internal set; }
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints a drop-down arrow with.</summary>
public sealed class ToolStripArrowRenderEventArgs : ToolStripItemRenderEventArgs {
  internal ToolStripArrowRenderEventArgs() { }

  /// <summary>The arrow's box.</summary>
  public Rectangle ArrowRectangle { get; internal set; }

  /// <summary>The arrow's colour.</summary>
  public Color ArrowColor { get; set; }

  /// <summary>Which way the arrow points.</summary>
  public ArrowDirection Direction { get; internal set; }
}
