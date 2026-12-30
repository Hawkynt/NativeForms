using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>The stock pointer shapes every platform provides.</summary>
public enum CursorKind {
  /// <summary>The default arrow pointer.</summary>
  Arrow,

  /// <summary>The pointing hand shown over links.</summary>
  Hand,

  /// <summary>The text-insertion I-beam.</summary>
  IBeam,

  /// <summary>The busy/wait indicator.</summary>
  Wait,

  /// <summary>The crosshair.</summary>
  Cross,

  /// <summary>The horizontal (west-east) resize arrows.</summary>
  SizeWE,

  /// <summary>The vertical (north-south) resize arrows.</summary>
  SizeNS,

  /// <summary>The diagonal (northwest-southeast) resize arrows.</summary>
  SizeNWSE,

  /// <summary>The diagonal (northeast-southwest) resize arrows.</summary>
  SizeNESW,

  /// <summary>The "not allowed" slashed circle.</summary>
  No,

  /// <summary>The four-headed move arrows.</summary>
  SizeAll,

  /// <summary>The arrow with a question mark shown for context help.</summary>
  Help,

  /// <summary>The arrow with a busy indicator — working in the background.</summary>
  AppStarting,

  /// <summary>The vertical-splitter cursor: parallel bars with east-west arrows.</summary>
  VSplit,

  /// <summary>The horizontal-splitter cursor: parallel bars with north-south arrows.</summary>
  HSplit,

  /// <summary>A custom bitmap cursor built from image bytes (a <c>.cur</c>/<c>.ani</c>/icon).</summary>
  Custom,
}

/// <summary>
/// A pointer shape, the moral equivalent of <c>System.Windows.Forms.Cursor</c> reduced to the stock
/// set every platform ships: it names a <see cref="CursorKind"/> and the backend resolves it to the
/// native cursor (<c>LoadCursorW(IDC_*)</c> on Win32, <c>gdk_cursor_new_from_name</c> on GTK). Stock
/// instances come from <see cref="Cursors"/>; a custom bitmap pointer comes from
/// <see cref="FromBytes(System.ReadOnlySpan{byte})"/> — a decoded <c>.cur</c>/<c>.ani</c>/icon with its
/// hotspot — which the backend turns into a native cursor (<c>gdk_cursor_new_from_pixbuf</c> on GTK,
/// <c>CreateIconIndirect</c> on Win32).
/// </summary>
public sealed partial class Cursor : System.IDisposable {
  /// <summary>
  /// The pointer's position in screen coordinates, readable outside any mouse event — pair it with
  /// <see cref="Control.PointToClient"/> to find where the pointer is over a control. Asks the running
  /// backend, or the registered one before <see cref="Application.Run(Form)"/>.
  /// </summary>
  /// <exception cref="PlatformNotSupportedException">No backend is registered for this platform.</exception>
  /// <exception cref="NotSupportedException">The backend cannot report the pointer position.</exception>
  /// <remarks>
  /// Setting it moves the pointer: <c>SetCursorPos</c> on Win32, <c>gdk_device_warp</c> on GTK (which Wayland
  /// compositors ignore) and <c>CGWarpMouseCursorPosition</c> on macOS; a backend that cannot leaves it where it is.
  /// </remarks>
  public static Point Position {
    get => Backend.GetCursorPosition() ?? throw new NotSupportedException("This backend cannot report the pointer position.");
    set => Backend.SetCursorPosition(value);
  }

  /// <summary>The running backend, or the registered one before <see cref="Application.Run(Form)"/>.</summary>
  private static IPlatformBackend Backend => Application.Current ?? BackendRegistry.Resolve();

  private static Rectangle _clip;

  /// <summary>
  /// The screen rectangle the pointer is confined to, as WinForms' <c>Cursor.Clip</c>: the virtual screen while it is
  /// free; <see cref="Rectangle.Empty"/> frees it. Win32 confines it (<c>ClipCursor</c>); GTK and Cocoa have no
  /// confinement outside a grab and only keep the rectangle, which reads back.
  /// </summary>
  public static Rectangle Clip {
    get => (Application.Current ?? BackendRegistry.TryResolve())?.GetCursorClip() is { } confined ? confined
      : _clip.IsEmpty ? Screen.VirtualScreen : _clip;
    set {
      _clip = value;
      (Application.Current ?? BackendRegistry.TryResolve())?.SetCursorClip(value.IsEmpty ? null : value);
    }
  }

  private static int _showCount;
  private static Cursor? _blank;

  /// <summary>Whether <see cref="Hide"/> was called more often than <see cref="Show"/>.</summary>
  internal static bool IsHidden => _showCount < 0;

  /// <summary>
  /// Hides the pointer over every open form, as WinForms' <c>Cursor.Hide()</c>: until as many <see cref="Show"/> calls
  /// follow, each control shows a transparent cursor. Done in the core, so every backend hides it the same way, over
  /// the application's own windows.
  /// </summary>
  public static void Hide() {
    if (--_showCount == -1)
      ApplyEverywhere();
  }

  /// <summary>Undoes one <see cref="Hide"/>; the last one gives every control its cursor back.</summary>
  public static void Show() {
    if (++_showCount == 0)
      ApplyEverywhere();
  }

  /// <summary>The fully transparent pointer a hidden cursor shows.</summary>
  private static Cursor Blank => _blank ??= new(new int[1], 1, 1, 0, 0);

  /// <summary>What every control of every open form shows over its own cursor: the hidden or application-wide one, or none.</summary>
  private static Cursor? Override => IsHidden ? Blank : _current;

  private static void ApplyEverywhere() {
    var cursor = Override;
    foreach (var form in Form.OpenWindows())
      Apply(form, cursor);
  }

  private static Cursor? _current;

  /// <summary>
  /// The cursor the application shows everywhere, over every control of every open form, as WinForms'
  /// <c>Cursor.Current</c> is used: set <see cref="Cursors.WaitCursor"/> before a long operation on the UI thread and
  /// <see cref="Cursors.Default"/> after it, which gives every control its own <see cref="Control.Cursor"/> back.
  /// </summary>
  /// <remarks>Reads <see cref="Cursors.Default"/> while no application-wide cursor is set.</remarks>
  public static Cursor Current {
    get => _current ?? Cursors.Default;
    set {
      _current = value is null || ReferenceEquals(value, Cursors.Default) ? null : value;
      ApplyEverywhere();
    }
  }

  /// <summary>Shows <paramref name="cursor"/> over a control and its descendants, or each one's own for <see langword="null"/>.</summary>
  private static void Apply(Control control, Cursor? cursor) {
    control.Peer?.SetCursor(cursor ?? control.Cursor);
    if (control.HasChildren)
      foreach (var child in control.Controls)
        Apply(child, cursor);
  }

  /// <summary>Creates the cursor for a stock shape. Use the shared <see cref="Cursors"/> instances.</summary>
  internal Cursor(CursorKind kind) => this.Kind = kind;

  /// <summary>
  /// Loads a cursor from a stream, as WinForms' <c>new Cursor(stream)</c>: a <c>.cur</c> (its hotspot kept), the first
  /// frame of an <c>.ani</c>, an icon or any still image (see <see cref="FromBytes"/>).
  /// </summary>
  /// <exception cref="System.ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
  /// <exception cref="System.FormatException">The stream holds no image NativeForms reads.</exception>
  public Cursor(Stream stream) : this(ImageDecoder.DecodeCursor(ReadAll(stream))) { }

  /// <summary>Loads a cursor from a file, as WinForms' <c>new Cursor(fileName)</c>; see <see cref="Cursor(Stream)"/>.</summary>
  /// <exception cref="System.ArgumentNullException"><paramref name="fileName"/> is <see langword="null"/>.</exception>
  /// <exception cref="FileNotFoundException">There is no such file.</exception>
  /// <exception cref="System.FormatException">The file holds no image NativeForms reads.</exception>
  public Cursor(string fileName) : this(ImageDecoder.DecodeCursor(File.ReadAllBytes(fileName ?? throw new System.ArgumentNullException(nameof(fileName))))) { }

  private Cursor((int Width, int Height, int[] Argb, int HotspotX, int HotspotY) decoded)
      : this(decoded.Argb, decoded.Width, decoded.Height, decoded.HotspotX, decoded.HotspotY) { }

  private static byte[] ReadAll(Stream stream) {
    System.ArgumentNullException.ThrowIfNull(stream);
    using var copy = new MemoryStream();
    stream.CopyTo(copy);
    return copy.ToArray();
  }

  /// <summary>Creates a custom bitmap cursor from ARGB pixels and a hotspot.</summary>
  internal Cursor(int[] pixels, int width, int height, int hotspotX, int hotspotY) {
    this.Kind = CursorKind.Custom;
    this.Pixels = pixels;
    this.Width = width;
    this.Height = height;
    this.HotspotX = hotspotX;
    this.HotspotY = hotspotY;
  }

  /// <summary>The pixel size: a bitmap cursor's own, a stock one's <see cref="SystemInformation.CursorSize"/>.</summary>
  public Size Size => this.Kind == CursorKind.Custom ? new(this.Width, this.Height) : SystemInformation.CursorSize;

  /// <summary>The pixel the pointer's position is, from the top-left: a bitmap cursor's hotspot; the platform keeps a stock one's.</summary>
  public Point HotSpot => new(this.HotspotX, this.HotspotY);

  /// <summary>Data the application keeps with the cursor.</summary>
  public object? Tag { get; set; }

  /// <summary>Kept for WinForms code: a cursor holds managed pixels only, and each backend owns the native cursor it makes of them.</summary>
  public void Dispose() { }

  /// <summary>
  /// A bitmap cursor's image through the running backend, for drawing it (the compatibility package's
  /// <c>Draw</c>), or <see langword="null"/> for a stock cursor, whose image is the platform's.
  /// </summary>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public IImage? ToImage() => this.Pixels is { } pixels ? Backend.CreateImage(this.Width, this.Height, pixels) : null;

  /// <summary>Whether two cursors show the same: stock cursors by shape, bitmap cursors by instance.</summary>
  public static bool operator ==(Cursor? left, Cursor? right)
      => ReferenceEquals(left, right) || (left is not null && right is not null && left.Kind != CursorKind.Custom && left.Kind == right.Kind);

  /// <summary>Whether two cursors show differently; the opposite of <c>==</c>.</summary>
  public static bool operator !=(Cursor? left, Cursor? right) => !(left == right);

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is Cursor other && this == other;

  /// <inheritdoc/>
  public override int GetHashCode() => this.Kind == CursorKind.Custom ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this) : (int)this.Kind;

  /// <summary>The stock shape this cursor renders as, or <see cref="CursorKind.Custom"/> for a bitmap.</summary>
  public CursorKind Kind { get; }

  /// <summary>The custom cursor's row-major ARGB pixels, or <see langword="null"/> for a stock cursor.</summary>
  internal int[]? Pixels { get; }

  /// <summary>The custom cursor's pixel width.</summary>
  internal int Width { get; }

  /// <summary>The custom cursor's pixel height.</summary>
  internal int Height { get; }

  /// <summary>The custom cursor's hotspot x — the pixel the click aligns to.</summary>
  internal int HotspotX { get; }

  /// <summary>The custom cursor's hotspot y.</summary>
  internal int HotspotY { get; }

  /// <summary>
  /// Builds a custom cursor from image bytes: a <c>.cur</c> (its hotspot is honoured), an animated
  /// <c>.ani</c> (its first frame), an <c>.ico</c> or any still image (hotspot at the top-left).
  /// Assign the result to <see cref="Control.Cursor"/> or <see cref="Cursors"/>-style usage.
  /// </summary>
  /// <exception cref="System.FormatException">The bytes are not a recognized image format.</exception>
  public static Cursor FromBytes(System.ReadOnlySpan<byte> data) {
    var (width, height, argb, hotspotX, hotspotY) = ImageDecoder.DecodeCursor(data);
    return new Cursor(argb, width, height, hotspotX, hotspotY);
  }

  /// <summary>Builds a custom cursor directly from row-major ARGB pixels and a hotspot.</summary>
  /// <exception cref="System.ArgumentException">The pixels are too few for the size.</exception>
  public static Cursor FromImage(int[] pixels, int width, int height, int hotspotX = 0, int hotspotY = 0) {
    System.ArgumentNullException.ThrowIfNull(pixels);
    if (width <= 0 || height <= 0 || pixels.Length < width * height)
      throw new System.ArgumentException("The pixel buffer is smaller than the given size.", nameof(pixels));

    return new Cursor(pixels, width, height, hotspotX, hotspotY);
  }
}

/// <summary>The shared instances of the stock cursors, mirroring <c>System.Windows.Forms.Cursors</c>.</summary>
public static partial class Cursors {
  /// <summary>The default arrow pointer.</summary>
  public static Cursor Arrow { get; } = new(CursorKind.Arrow);

  /// <summary>The pointing hand shown over links.</summary>
  public static Cursor Hand { get; } = new(CursorKind.Hand);

  /// <summary>The text-insertion I-beam.</summary>
  public static Cursor IBeam { get; } = new(CursorKind.IBeam);

  /// <summary>The busy/wait indicator.</summary>
  public static Cursor Wait { get; } = new(CursorKind.Wait);

  /// <summary>The crosshair.</summary>
  public static Cursor Cross { get; } = new(CursorKind.Cross);

  /// <summary>The horizontal (west-east) resize arrows.</summary>
  public static Cursor SizeWE { get; } = new(CursorKind.SizeWE);

  /// <summary>The vertical (north-south) resize arrows.</summary>
  public static Cursor SizeNS { get; } = new(CursorKind.SizeNS);

  /// <summary>The diagonal (northwest-southeast) resize arrows.</summary>
  public static Cursor SizeNWSE { get; } = new(CursorKind.SizeNWSE);

  /// <summary>The diagonal (northeast-southwest) resize arrows.</summary>
  public static Cursor SizeNESW { get; } = new(CursorKind.SizeNESW);

  /// <summary>The "not allowed" slashed circle.</summary>
  public static Cursor No { get; } = new(CursorKind.No);

  /// <summary>The default arrow pointer — the Windows Forms alias for <see cref="Arrow"/>.</summary>
  public static Cursor Default => Arrow;

  /// <summary>The busy/wait indicator — the Windows Forms alias for <see cref="Wait"/>.</summary>
  public static Cursor WaitCursor => Wait;

  /// <summary>The four-headed move arrows.</summary>
  public static Cursor SizeAll { get; } = new(CursorKind.SizeAll);

  /// <summary>The arrow with a question mark shown for context help.</summary>
  public static Cursor Help { get; } = new(CursorKind.Help);

  /// <summary>The arrow with a busy indicator — working in the background.</summary>
  public static Cursor AppStarting { get; } = new(CursorKind.AppStarting);

  /// <summary>The vertical-splitter cursor.</summary>
  public static Cursor VSplit { get; } = new(CursorKind.VSplit);

  /// <summary>The horizontal-splitter cursor.</summary>
  public static Cursor HSplit { get; } = new(CursorKind.HSplit);

  private static Cursor? _noMove2D, _noMoveHoriz, _noMoveVert, _panEast, _panNE, _panNorth, _panNW, _panSE, _panSouth, _panSW, _panWest, _upArrow;

  // The shapes no platform ships under one name (WinForms carries them as its own resources): bitmap cursors drawn
  // once, on first use, so every backend shows them the same.

  /// <summary>The mouse-wheel scroll origin when the view scrolls both ways: a dot with four arrows.</summary>
  public static Cursor NoMove2D => _noMove2D ??= CursorShapes.Pan(CursorShapes.North | CursorShapes.South | CursorShapes.East | CursorShapes.West);

  /// <summary>The mouse-wheel scroll origin when the view scrolls only sideways: a dot with an arrow left and right.</summary>
  public static Cursor NoMoveHoriz => _noMoveHoriz ??= CursorShapes.Pan(CursorShapes.East | CursorShapes.West);

  /// <summary>The mouse-wheel scroll origin when the view scrolls only up and down: a dot with an arrow up and down.</summary>
  public static Cursor NoMoveVert => _noMoveVert ??= CursorShapes.Pan(CursorShapes.North | CursorShapes.South);

  /// <summary>Mouse-wheel scrolling to the right.</summary>
  public static Cursor PanEast => _panEast ??= CursorShapes.Pan(CursorShapes.East);

  /// <summary>Mouse-wheel scrolling up and to the right.</summary>
  public static Cursor PanNE => _panNE ??= CursorShapes.Pan(CursorShapes.NorthEast);

  /// <summary>Mouse-wheel scrolling up.</summary>
  public static Cursor PanNorth => _panNorth ??= CursorShapes.Pan(CursorShapes.North);

  /// <summary>Mouse-wheel scrolling up and to the left.</summary>
  public static Cursor PanNW => _panNW ??= CursorShapes.Pan(CursorShapes.NorthWest);

  /// <summary>Mouse-wheel scrolling down and to the right.</summary>
  public static Cursor PanSE => _panSE ??= CursorShapes.Pan(CursorShapes.SouthEast);

  /// <summary>Mouse-wheel scrolling down.</summary>
  public static Cursor PanSouth => _panSouth ??= CursorShapes.Pan(CursorShapes.South);

  /// <summary>Mouse-wheel scrolling down and to the left.</summary>
  public static Cursor PanSW => _panSW ??= CursorShapes.Pan(CursorShapes.SouthWest);

  /// <summary>Mouse-wheel scrolling to the left.</summary>
  public static Cursor PanWest => _panWest ??= CursorShapes.Pan(CursorShapes.West);

  /// <summary>An arrow pointing up, its hotspot at the tip, marking an insertion point.</summary>
  public static Cursor UpArrow => _upArrow ??= CursorShapes.UpArrow();
}

/// <summary>Draws the bitmap stock cursors: white shapes with a black outline on 32 × 32 transparent pixels.</summary>
internal static partial class CursorShapes {
  internal const int North = 1, NorthEast = 2, East = 4, SouthEast = 8, South = 16, SouthWest = 32, West = 64, NorthWest = 128;

  private const int Side = 32;
  private const int Centre = 16;

  /// <summary>A dot in the middle with an arrowhead toward each direction flagged, the hotspot on the dot.</summary>
  internal static Cursor Pan(int directions) => Draw((x, y) => {
    var (dx, dy) = (x + 0.5 - Centre, y + 0.5 - Centre);
    if ((dx * dx) + (dy * dy) <= 9)
      return true;

    for (var i = 0; i < 8; ++i) {
      if ((directions & (1 << i)) == 0)
        continue;

      // Direction i is i·45° clockwise from north; the head's tip sits 13 px out, its base 7 px out and 10 px wide.
      var angle = i * Math.PI / 4;
      var (ux, uy) = (Math.Sin(angle), -Math.Cos(angle));
      var along = (dx * ux) + (dy * uy);
      var across = Math.Abs((dx * -uy) + (dy * ux));
      if (along is >= 7 and <= 13 && across <= (13 - along) * 5 / 6)
        return true;
    }

    return false;
  }, Centre, Centre);

  /// <summary>An upward arrow: a head and a shaft, the hotspot at its tip.</summary>
  internal static Cursor UpArrow() => Draw((x, y) => {
    var dx = Math.Abs(x + 0.5 - Centre);
    return (y is >= 1 and < 12 && dx <= (y - 0.5) * 0.6) || (y is >= 12 and < 30 && dx <= 2);
  }, Centre, 1);

  private static Cursor Draw(Func<int, int, bool> inside, int hotspotX, int hotspotY) {
    const int White = unchecked((int)0xFFFFFFFF), Black = unchecked((int)0xFF000000);
    var pixels = new int[Side * Side];
    for (var y = 0; y < Side; ++y)
      for (var x = 0; x < Side; ++x) {
        if (inside(x, y)) {
          pixels[(y * Side) + x] = White;
          continue;
        }

        for (var ny = Math.Max(0, y - 1); ny <= Math.Min(Side - 1, y + 1) && pixels[(y * Side) + x] == 0; ++ny)
          for (var nx = Math.Max(0, x - 1); nx <= Math.Min(Side - 1, x + 1); ++nx)
            if (inside(nx, ny)) {
              pixels[(y * Side) + x] = Black;
              break;
            }
      }

    return new(pixels, Side, Side, hotspotX, hotspotY);
  }
}
