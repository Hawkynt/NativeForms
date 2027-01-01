using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Shows help, the moral equivalent of <c>System.Windows.Forms.Help</c>: a help string as a small
/// popup beside a control (<see cref="ShowPopup"/>), or a help target — a web page, an HTML file, a
/// compiled help file — opened by the desktop's own handler for it (<see cref="ShowHelp(Control, string)"/>).
/// <see cref="HelpProvider"/> calls these when F1 is pressed; an application can call them directly.
/// </summary>
/// <remarks>
/// A help target is opened through <see cref="IPlatformBackend.OpenUri"/>: <c>ShellExecute</c> on
/// Windows, <c>gtk_show_uri_on_window</c> on GTK and <c>NSWorkspace</c> on macOS. A relative path is
/// resolved against the application's folder (<see cref="AppDomain.BaseDirectory"/>), so a help file
/// shipped beside the executable is found however the application was started.
/// </remarks>
public static class Help {
  /// <summary>The widest a help popup grows before its text wraps, in logical pixels.</summary>
  internal const int PopupMaxWidth = 320;

  /// <summary>The space between the popup's border and its text, in logical pixels.</summary>
  internal const int PopupPadding = 6;

  private static IPopupPeer? _popup;
  private static IPlatformBackend? _popupBackend;
  private static IWindowPeer? _popupOwner;
  private static List<string> _lines = [];
  private static int _lineHeight;
  private static int _padding;

  /// <summary>
  /// Shows <paramref name="caption"/> in a popup whose top-left corner is at
  /// <paramref name="location"/> (screen coordinates), wrapped to a readable width and painted in the
  /// desktop theme. A click anywhere, Escape or any key on the popup closes it. Returns whether it
  /// showed, which it cannot while <paramref name="parent"/> is not realized or the caption is empty.
  /// </summary>
  public static bool ShowPopup(Control parent, string caption, Point location) {
    ArgumentNullException.ThrowIfNull(parent);
    ArgumentNullException.ThrowIfNull(caption);
    if (parent.Backend is not { } backend || caption.Length == 0)
      return false;

    var font = Application.ThemeFor(backend).DefaultFont;
    var padding = parent.LogicalToDevice(PopupPadding);
    var textWidth = Math.Max(1, parent.LogicalToDevice(PopupMaxWidth) - (2 * padding));
    var lines = TextWrapper.Wrap(caption, textWidth, line => backend.MeasureText(line, font).Width, breakLongWords: true);
    int width = 0, lineHeight = 0;
    foreach (var line in lines) {
      var size = backend.MeasureText(line.Length == 0 ? " " : line, font);
      width = Math.Max(width, size.Width);
      lineHeight = Math.Max(lineHeight, size.Height);
    }

    var popup = _popup;
    var owner = parent.OwnerWindowPeer;
    if (popup is null || !ReferenceEquals(_popupBackend, backend) || !ReferenceEquals(_popupOwner, owner)) {
      _popup?.Dispose();
      _popupBackend = backend;
      _popupOwner = owner;
      _popup = popup = backend.CreatePopup(owner);

      // Help is read, then put away: the click that closes it belongs to it, as it does for a menu.
      popup.LightDismiss = true;
      popup.Paint += OnPopupPaint;
      popup.KeyDown += static (_, _) => HidePopup();
      popup.MouseDown += static (_, _) => HidePopup();
    }

    _lines = lines;
    _lineHeight = lineHeight;
    _padding = padding;
    popup.ShowAt(location, new(width + (2 * padding), (lines.Count * lineHeight) + (2 * padding)));
    popup.InvalidateAll();
    return true;
  }

  /// <summary>Opens a help target (see <see cref="ShowHelp(Control?, string, HelpNavigator, object?)"/>) at its contents.</summary>
  public static bool ShowHelp(Control? parent, string url) => ShowHelp(parent, url, HelpNavigator.TableOfContents, null);

  /// <summary>Opens a help target (see <see cref="ShowHelp(Control?, string, HelpNavigator, object?)"/>) at the part <paramref name="navigator"/> names.</summary>
  public static bool ShowHelp(Control? parent, string url, HelpNavigator navigator) => ShowHelp(parent, url, navigator, null);

  /// <summary>Opens a help target at the topic <paramref name="keyword"/> names, or at its contents when there is none.</summary>
  public static bool ShowHelp(Control? parent, string url, string? keyword)
      => string.IsNullOrEmpty(keyword)
          ? ShowHelp(parent, url, HelpNavigator.TableOfContents, null)
          : ShowHelp(parent, url, HelpNavigator.Topic, keyword);

  /// <summary>
  /// Opens the help target <paramref name="url"/> — a web address, a document path (relative to the
  /// application's folder) or a <c>file:</c> URI — with the desktop's handler for it. With
  /// <see cref="HelpNavigator.Topic"/> a string <paramref name="parameter"/> names the page to open,
  /// relative to the target (<c>names.html</c>, <c>#names</c>) or as an address of its own; every other
  /// navigator opens the target itself, and so does a compiled help file (<c>.chm</c>), which its viewer
  /// opens whole. Returns whether the platform accepted the target; <see langword="false"/> as well while
  /// <paramref name="parent"/> is not realized, or with no parent before the application runs.
  /// </summary>
  public static bool ShowHelp(Control? parent, string url, HelpNavigator command, object? parameter) {
    ArgumentNullException.ThrowIfNull(url);
    var backend = parent is null ? Application.Current : parent.Backend;
    return backend is not null && Resolve(url, command, parameter) is { } uri && backend.OpenUri(uri);
  }

  /// <summary>Opens a help target at its index.</summary>
  public static bool ShowHelpIndex(Control? parent, string url) => ShowHelp(parent, url, HelpNavigator.Index, null);

  /// <summary>Closes the help popup, if one is up.</summary>
  internal static void HidePopup() => _popup?.Hide();

  /// <summary>
  /// The absolute URI a help target and navigator open, or <see langword="null"/> for a blank target.
  /// </summary>
  internal static string? Resolve(string url, HelpNavigator navigator, object? parameter) {
    if (string.IsNullOrWhiteSpace(url))
      return null;

    var target = ToUri(url.Trim());
    if (navigator != HelpNavigator.Topic || parameter is not string topic || string.IsNullOrWhiteSpace(topic) || IsCompiledHelp(target))
      return target.AbsoluteUri;

    topic = topic.Trim();
    return (Uri.TryCreate(topic, UriKind.Absolute, out var absolute) ? absolute : new Uri(target, topic)).AbsoluteUri;
  }

  /// <summary>An absolute address as it is; a path, relative ones against the application's folder, as a file URI.</summary>
  private static Uri ToUri(string url)
      => Uri.TryCreate(url, UriKind.Absolute, out var uri)
          ? uri
          : new Uri(Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, url)));

  /// <summary>Whether a target is a compiled HTML help file, which only its own viewer can look inside.</summary>
  private static bool IsCompiledHelp(Uri target)
      => target.IsFile && string.Equals(Path.GetExtension(target.LocalPath), ".chm", StringComparison.OrdinalIgnoreCase);

  /// <summary>Paints the popup: themed background, border and the wrapped help text.</summary>
  private static void OnPopupPaint(object? sender, PaintEventArgs e) {
    if (_popupBackend is not { } backend)
      return;

    var theme = Application.ThemeFor(backend);
    var g = e.Graphics;
    var width = 0;
    foreach (var line in _lines)
      width = Math.Max(width, g.MeasureText(line, theme.DefaultFont).Width);

    var bounds = new Rectangle(0, 0, width + (2 * _padding), (_lines.Count * _lineHeight) + (2 * _padding));
    g.FillRectangle(theme.FieldBackground, bounds);
    g.DrawRectangle(theme.Border, new(0, 0, bounds.Width, bounds.Height));
    for (var i = 0; i < _lines.Count; ++i)
      g.DrawText(_lines[i], theme.DefaultFont, theme.ControlText, new(_padding, _padding + (i * _lineHeight), width, _lineHeight));
  }
}
