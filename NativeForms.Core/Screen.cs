using System.Drawing;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>One monitor as a backend reports it, in screen coordinates (top-left origin of the primary monitor).</summary>
/// <param name="Bounds">The monitor's whole area.</param>
/// <param name="WorkingArea">The part not covered by task bars, docks and panels.</param>
/// <param name="Primary">Whether it is the primary monitor.</param>
/// <param name="DeviceName">The platform's name for it (<c>\\.\DISPLAY1</c>, a connector, a model).</param>
/// <param name="BitsPerPixel">The colour depth.</param>
public readonly record struct ScreenInfo(Rectangle Bounds, Rectangle WorkingArea, bool Primary, string DeviceName, int BitsPerPixel = 32);

/// <summary>
/// A display monitor, as WinForms' <c>System.Windows.Forms.Screen</c>: <see cref="AllScreens"/>,
/// <see cref="PrimaryScreen"/>, the monitor a control, point or rectangle is on, and each monitor's
/// <see cref="Bounds"/> and <see cref="WorkingArea"/>. Asks the running backend (<c>EnumDisplayMonitors</c> on
/// Win32, <c>GdkMonitor</c> on GTK, <c>NSScreen</c> on Cocoa) on every call, so a monitor plugged in later shows.
/// </summary>
/// <remarks>Without a backend, or on one that cannot enumerate monitors, there is one screen of the size
/// <see cref="IPlatformBackend.GetScreenSize"/> reports (1920 × 1080 with no backend at all).</remarks>
public sealed class Screen {
  private readonly ScreenInfo _info;

  private Screen(ScreenInfo info) => _info = info;

  /// <summary>The monitor's whole area, in screen coordinates.</summary>
  public Rectangle Bounds => _info.Bounds;

  /// <summary>The monitor's area without task bars, docks and panels: where a window is fully visible.</summary>
  public Rectangle WorkingArea => _info.WorkingArea;

  /// <summary>Whether this is the primary monitor.</summary>
  public bool Primary => _info.Primary;

  /// <summary>The platform's name for the monitor.</summary>
  public string DeviceName => _info.DeviceName;

  /// <summary>The monitor's colour depth in bits per pixel.</summary>
  public int BitsPerPixel => _info.BitsPerPixel;

  /// <summary>Every monitor of the desktop, the primary one first.</summary>
  public static Screen[] AllScreens {
    get {
      var infos = Query();
      var screens = new Screen[infos.Count];
      var primary = 0;
      for (var i = 0; i < infos.Count; ++i)
        if (infos[i].Primary) {
          primary = i;
          break;
        }

      screens[0] = new(infos[primary]);
      for (int i = 0, next = 1; i < infos.Count; ++i)
        if (i != primary)
          screens[next++] = new(infos[i]);
      return screens;
    }
  }

  /// <summary>The primary monitor.</summary>
  public static Screen PrimaryScreen => AllScreens[0];

  /// <summary>The bounds of all monitors together: the virtual screen.</summary>
  internal static Rectangle VirtualScreen {
    get {
      var union = Rectangle.Empty;
      foreach (var info in Query())
        union = union.IsEmpty ? info.Bounds : Rectangle.Union(union, info.Bounds);
      return union;
    }
  }

  /// <summary>The monitor that holds the largest part of <paramref name="control"/>, or the primary one for a control not on screen yet.</summary>
  public static Screen FromControl(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    if (!control.IsHandleCreated)
      return control.FindForm() is { } form && !ReferenceEquals(form, control) ? FromControl(form) : FromRectangle(control.Bounds);
    return FromRectangle(control.RectangleToScreen(new Rectangle(Point.Empty, control.Size)));
  }

  /// <summary>The monitor that holds the largest part of the window of <paramref name="handle"/>'s form, or the primary one.</summary>
  public static Screen FromHandle(nint handle)
      => Form.FromNativeWindow(handle) is { } form ? FromControl(form) : PrimaryScreen;

  /// <summary>The monitor that holds <paramref name="point"/>, else the one nearest to it.</summary>
  public static Screen FromPoint(Point point) => FromRectangle(new(point, new Size(1, 1)));

  /// <summary>The monitor that holds the largest part of <paramref name="rectangle"/>, else the one nearest to it.</summary>
  public static Screen FromRectangle(Rectangle rectangle) {
    var screens = AllScreens;
    Screen? best = null;
    long bestArea = -1, bestDistance = long.MaxValue;
    foreach (var screen in screens) {
      var overlap = Rectangle.Intersect(screen.Bounds, rectangle);
      var area = overlap.IsEmpty ? 0 : (long)overlap.Width * overlap.Height;
      if (area > bestArea) {
        (best, bestArea) = (screen, area);
        bestDistance = area > 0 ? 0 : Distance(screen.Bounds, rectangle);
      } else if (area == 0 && bestArea == 0 && Distance(screen.Bounds, rectangle) is var distance && distance < bestDistance)
        (best, bestDistance) = (screen, distance);
    }

    return best ?? screens[0];
  }

  /// <summary>The working area of the monitor that holds the largest part of <paramref name="control"/>.</summary>
  public static Rectangle GetWorkingArea(Control control) => FromControl(control).WorkingArea;

  /// <summary>The working area of the monitor that holds <paramref name="point"/>.</summary>
  public static Rectangle GetWorkingArea(Point point) => FromPoint(point).WorkingArea;

  /// <summary>The bounds of the monitor that holds the largest part of <paramref name="control"/>.</summary>
  public static Rectangle GetBounds(Control control) => FromControl(control).Bounds;

  /// <summary>The bounds of the monitor that holds <paramref name="point"/>.</summary>
  public static Rectangle GetBounds(Point point) => FromPoint(point).Bounds;

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is Screen other && other._info == _info;

  /// <inheritdoc/>
  public override int GetHashCode() => _info.GetHashCode();

  /// <inheritdoc/>
  public override string ToString() => $"Screen[Bounds={this.Bounds} WorkingArea={this.WorkingArea} Primary={this.Primary} DeviceName={this.DeviceName}]";

  /// <summary>The squared gap between two rectangles that do not overlap.</summary>
  private static long Distance(Rectangle a, Rectangle b) {
    long dx = Math.Max(0, Math.Max(a.Left - b.Right, b.Left - a.Right));
    long dy = Math.Max(0, Math.Max(a.Top - b.Bottom, b.Top - a.Bottom));
    return (dx * dx) + (dy * dy);
  }

  /// <summary>The monitors the backend reports, else one of its screen size.</summary>
  private static IReadOnlyList<ScreenInfo> Query() {
    var backend = Application.Current ?? BackendRegistry.TryResolve();
    if (backend?.GetScreens() is { Count: > 0 } screens)
      return screens;

    var size = backend?.GetScreenSize() ?? new Size(1920, 1080);
    var bounds = new Rectangle(Point.Empty, size);
    return [new ScreenInfo(bounds, bounds, true, "DISPLAY1")];
  }
}
