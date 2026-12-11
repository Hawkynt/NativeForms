using System.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms;

/// <summary>How a <see cref="TextMarker"/> is drawn.</summary>
public enum TextMarkerKind {
  /// <summary>A wavy line under the text — a diagnostic.</summary>
  Squiggle,

  /// <summary>A filled background behind the text — a search hit, a reference, a matched bracket.</summary>
  Background,

  /// <summary>A rectangle around the text.</summary>
  Border,

  /// <summary>A line through the middle of the text.</summary>
  Strikethrough,

  /// <summary>A straight line under the text.</summary>
  Underline,
}

/// <summary>What happens to a <see cref="TextMarker"/> when an edit removes all of its text.</summary>
public enum TextMarkerTrackingMode {
  /// <summary>The marker stays, collapsed to zero length at the edit — and grows again with nothing.</summary>
  Collapse,

  /// <summary>The marker is removed from its editor.</summary>
  Remove,
}

/// <summary>
/// A decorated range of a <see cref="CodeTextBox"/>'s text — a squiggle, a highlight, a border — that
/// moves and shrinks with edits. Create it with <see cref="CodeTextBox.AddMarker(int, int, TextMarkerKind)"/>; changing a
/// property repaints the editor.
/// </summary>
public sealed class TextMarker : TextSegment {
  internal CodeTextBox? _box;

  /// <summary>Creates a detached marker; <see cref="CodeTextBox.AddMarker(TextMarker)"/> attaches it.</summary>
  /// <param name="startOffset">The offset of the first character covered.</param>
  /// <param name="length">The number of characters covered.</param>
  /// <param name="kind">How it is drawn.</param>
  public TextMarker(int startOffset, int length, TextMarkerKind kind = TextMarkerKind.Squiggle) : base(startOffset, length) => this.Kind = kind;

  /// <summary>How the marker is drawn.</summary>
  public TextMarkerKind Kind {
    get => field;
    set { if (field != value) { field = value; this.Repaint(); } }
  }

  /// <summary>The colour of the line, border or background; <see cref="Color.Empty"/> picks the kind's
  /// default: red for a squiggle, the theme accent for the others (tinted, for a background).</summary>
  public Color Color {
    get => field;
    set { if (field != value) { field = value; this.Repaint(); } }
  }

  /// <summary>Shown in a tooltip while the pointer rests on the marker's text; <see langword="null"/> for none.</summary>
  public string? ToolTipText { get; set; }

  /// <summary>What happens when an edit removes all of the marker's text. Defaults to <see cref="TextMarkerTrackingMode.Collapse"/>.</summary>
  public TextMarkerTrackingMode TrackingMode { get; set; }

  /// <summary>Any value the application wants to keep with the marker — the diagnostic it shows, say.</summary>
  public object? Tag { get; set; }

  /// <summary>The editor the marker belongs to, or <see langword="null"/> once removed.</summary>
  public CodeTextBox? Owner => _box;

  /// <inheritdoc/>
  protected override void OnSegmentChanged() => this.Repaint();

  private void Repaint() => _box?.Invalidate();
}

/// <summary>The glyph a <see cref="GutterMarker"/> draws in the editor's marker margin.</summary>
public enum GutterMarkerKind {
  /// <summary>A red circle with a cross.</summary>
  Error,

  /// <summary>An amber triangle with an exclamation mark.</summary>
  Warning,

  /// <summary>A blue circle with an "i".</summary>
  Information,

  /// <summary>A filled red dot.</summary>
  Breakpoint,

  /// <summary>A blue bookmark tab.</summary>
  Bookmark,

  /// <summary>A bar at the margin's edge flagging a changed line.</summary>
  ChangedLine,
}

/// <summary>
/// A glyph beside one line of a <see cref="CodeTextBox"/> — an error, a breakpoint, a bookmark — that
/// stays with its line as lines are inserted or removed above it. Create it with
/// <see cref="CodeTextBox.AddGutterMarker(int, GutterMarkerKind)"/>.
/// </summary>
public sealed class GutterMarker : TextSegment {
  internal CodeTextBox? _box;
  private readonly int _line;

  /// <summary>Creates a detached marker for <paramref name="line"/>; <see cref="CodeTextBox.AddGutterMarker(GutterMarker)"/> attaches it.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="line"/> is negative.</exception>
  public GutterMarker(int line, GutterMarkerKind kind) {
    ArgumentOutOfRangeException.ThrowIfNegative(line);
    _line = line;
    this.Kind = kind;
  }

  /// <summary>The glyph drawn.</summary>
  public GutterMarkerKind Kind {
    get => field;
    set { if (field != value) { field = value; _box?.Invalidate(); } }
  }

  /// <summary>Replaces the kind's colour; <see cref="Color.Empty"/> keeps it.</summary>
  public Color Color {
    get => field;
    set { if (field != value) { field = value; _box?.Invalidate(); } }
  }

  /// <summary>The zero-based line the marker sits on, following edits while attached.</summary>
  public int Line => _box is { } box ? box.GetLineFromCharIndex(this.StartOffset) : _line;

  /// <summary>Shown in a tooltip while the pointer rests on the glyph; <see langword="null"/> for none.</summary>
  public string? ToolTipText { get; set; }

  /// <summary>Any value the application wants to keep with the marker.</summary>
  public object? Tag { get; set; }

  /// <summary>The editor the marker belongs to, or <see langword="null"/> once removed.</summary>
  public CodeTextBox? Owner => _box;

  internal int RequestedLine => _line;
}

/// <summary>Data for <see cref="CodeTextBox.GutterMarkerClick"/>: the line clicked in the marker margin and the markers on it.</summary>
public sealed class GutterMarkerClickEventArgs(int line, IReadOnlyList<GutterMarker> markers, MouseButtons button) : EventArgs {
  /// <summary>The zero-based line clicked.</summary>
  public int Line { get; } = line;

  /// <summary>The markers on that line, possibly none — a click on an empty line can add a breakpoint.</summary>
  public IReadOnlyList<GutterMarker> Markers { get; } = markers;

  /// <summary>The mouse button pressed.</summary>
  public MouseButtons Button { get; } = button;
}

/// <summary>
/// Data for <see cref="CodeTextBox.MouseHoverOffset"/>: the pointer rested on the text. Call
/// <see cref="CodeTextBox.ShowToolTip(string)"/> (or set <see cref="Handled"/>) to replace the tooltip
/// the markers there would show.
/// </summary>
public sealed class CodeHoverEventArgs(int offset, Point location) : EventArgs {
  /// <summary>The text offset under the pointer.</summary>
  public int Offset { get; } = offset;

  /// <summary>The pointer in client coordinates.</summary>
  public Point Location { get; } = location;

  /// <summary>Set to suppress the markers' own tooltip.</summary>
  public bool Handled { get; set; }
}
