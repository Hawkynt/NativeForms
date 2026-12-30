using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// The macOS (Cocoa/AppKit) backend: native windows and widget peers, the <c>NSApplication</c> loop,
/// native dialogs, and owner-drawn rendering through CoreGraphics/CoreText. It is still under
/// construction; the gaps are documented in <c>docs/backends.md</c> and tracked in <c>docs/PRD.md</c>.
/// </summary>
public sealed partial class CocoaBackend : IPlatformBackend {
  /// <inheritdoc/>
  public string Name => "Cocoa";

  /// <inheritdoc/>
  public bool IsSupported => OperatingSystem.IsMacOS();

  /// <summary>Cocoa hands the input of realized forms and native controls to their <c>WndProc</c> as synthesized messages.</summary>
  public bool SynthesizesWindowMessages => true;

  private ITheme? _theme;
  private CocoaPrintSystem? _printing;

  /// <inheritdoc/>
  /// <remarks>
  /// Read from the desktop on first ask and kept, which is what a theme being an immutable snapshot
  /// means. The first ask comes with the first control, by which point <c>NSApplication</c> exists
  /// and the semantic colours have an appearance to resolve against. The snapshot is dropped when the
  /// appearance changes, so the next ask reads the palette the user just switched to.
  /// </remarks>
  public ITheme Theme => _theme ??= new CocoaTheme();

  private static partial class AppearanceNames {
    internal static readonly nint Dark = CocoaRuntime.Constant("NSAppearanceNameDarkAqua");
    internal static readonly nint Light = CocoaRuntime.Constant("NSAppearanceNameAqua");
  }

  private bool? _explicitDark;

  /// <inheritdoc/>
  public void SetApplicationAppearance(bool? dark) {
    if (dark == _explicitDark || !OperatingSystem.IsMacOSVersionAtLeast(10, 14))
      return;

    var app = CocoaRuntime.SendToClass("NSApplication", "sharedApplication");
    if (app == 0 || !CocoaRuntime.Responds(app, "setAppearance:"))
      return;

    nint appearance = 0;
    if (dark is { } useDark) {
      var name = useDark ? AppearanceNames.Dark : AppearanceNames.Light;
      if (name == 0)
        return;

      appearance = CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSAppearance"),
        CocoaRuntime.sel_registerName("appearanceNamed:"), name);
      if (appearance == 0)
        return;
    }

    // Changing the effective appearance can synchronously notify observers.
    _explicitDark = dark;
    _theme = null;
    CocoaRuntime.SendVoid(app, CocoaRuntime.sel_registerName("setAppearance:"), appearance);
  }

  /// <summary>The KVO observer watching the application's appearance, or zero while none is installed.</summary>
  private nint _appearance;

  /// <inheritdoc/>
  /// <remarks>
  /// <para>
  /// A desktop switched into dark mode while the application is running changes <c>NSApp</c>'s
  /// <c>effectiveAppearance</c>, which is a property rather than a notification — so the observation is
  /// KVO, through the run-time class in <see cref="CocoaAppearanceObserver"/>.
  /// </para>
  /// <para>
  /// It is installed on the first subscriber rather than in the constructor, because the property
  /// belongs to <c>NSApplication</c> and the backend is built before there is one. A failed attempt
  /// leaves nothing behind and is simply made again by the next subscriber, which is every owner-drawn
  /// control as it realizes — so the observation arms itself as soon as there is an application to
  /// watch, without anything having to know when that was.
  /// </para>
  /// </remarks>
  public event EventHandler? ThemeChanged {
    add {
      if (_appearance == 0)
        _appearance = CocoaAppearanceObserver.Observe(this.OnAppearanceChanged);

      _themeChanged += value;
    }

    remove => _themeChanged -= value;
  }

  private EventHandler? _themeChanged;

  /// <summary>
  /// The appearance changed: throw the snapshot away and tell everything painting from it.
  /// </summary>
  /// <remarks>
  /// In that order, because a handler's first move is to repaint and a repaint reads
  /// <see cref="Theme"/> — so the fresh palette has to be what the next ask builds, not the one the
  /// event was raised against.
  /// </remarks>
  private void OnAppearanceChanged() {
    _theme = null;
    _themeChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Always 1. AppKit lays out and draws in points and maps them onto the screen's pixels itself: on a
  /// Retina display a view's frame, its events and the context it draws on are all in points, with
  /// twice as many pixels below. A toolkit length is a point, so reporting the screen's
  /// <c>backingScaleFactor</c> here scaled every <see cref="Control.LogicalToDevice(int)"/> length a
  /// second time, and a ribbon's 32-point icon box became 64 points. What a paint needs to know about
  /// the pixels is <see cref="Drawing.IGraphics.DeviceScale"/>.
  /// </remarks>
  public double GetDpiScale() => 1.0;

  /// <inheritdoc/>
  /// <remarks>A unit is the point: CoreText draws a font of so many points as so many units.</remarks>
  public double TextUnitsPerPoint => 1.0;

  /// <inheritdoc/>
  public IPrintSystem? Printing => _printing ??= new CocoaPrintSystem(this);

  /// <inheritdoc/>
  public IWindowPeer CreateWindow() => new CocoaWindowPeer(this);

  /// <inheritdoc/>
  public ICanvasPeer CreateCanvas() => new CocoaCanvasPeer();

  /// <inheritdoc/>
  public IPopupPeer CreatePopup(IWindowPeer? owner) => new CocoaPopupPeer();

  /// <inheritdoc/>
  public IImage CreateImage(int width, int height, ReadOnlySpan<int> argb) => new CocoaImage(width, height, argb);

  /// <inheritdoc/>
  public IBitmapSurface CreateBitmapSurface(int width, int height, Color background)
      => new CocoaBitmapSurface(width, height, background);

  /// <inheritdoc/>
  /// <inheritdoc/>
  /// <remarks>
  /// A managed timer that hands its tick back through <see cref="Post"/>, so the callback runs on the
  /// UI thread with everything else the loop drains. An <c>NSTimer</c> would want a target object with
  /// an Objective-C method on it — a class built at run time purely to receive one message — which is
  /// more machinery than a queue drain for the same guarantee.
  /// </remarks>
  public ITimerPeer CreateTimer() => new CocoaTimerPeer(this);

  /// <inheritdoc/>
  /// <remarks>
  /// An <c>NSStatusItem</c> in the shared status bar — this desktop's menu bar is where Windows has a
  /// notification area, and it is the only tray surface macOS has.
  /// </remarks>
  public INotifyIconPeer CreateNotifyIcon() => new CocoaNotifyIconPeer();

  /// <inheritdoc/>
  /// <remarks>Lite mode draws shapes without anti-aliasing. AppKit already buffers every view, so there is
  /// no extra buffer of the toolkit's own to drop. Remote sessions are not detected on macOS.</remarks>
  public void SetLiteRendering(bool lite) => CocoaGraphics.Lite = lite;

  /// <inheritdoc/>
  public void Beep() {
    if (CocoaRuntime.Available)
      CocoaNative.NSBeep();
  }

  /// <inheritdoc/>
  public bool? ClientAreaAnimation {
    get {
      var workspace = CocoaRuntime.SendToClass("NSWorkspace", "sharedWorkspace");
      const string Selector = "accessibilityDisplayShouldReduceMotion";
      return CocoaRuntime.Responds(workspace, Selector)
          ? !CocoaRuntime.SendBool(workspace, CocoaRuntime.sel_registerName(Selector))
          : null;
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <c>+[NSEvent mouseLocation]</c> is in Cocoa's bottom-left screen space; it is flipped against the
  /// main display's height, the same flip <see cref="CocoaRuntime.TryScreenPoint"/> makes.
  /// </remarks>
  public Point? GetCursorPosition() => CursorPosition();

  /// <inheritdoc/>
  /// <remarks><c>CGWarpMouseCursorPosition</c>, whose global display space has the same top-left origin as the toolkit's screen space.</remarks>
  public bool SetCursorPosition(Point screen) => CocoaNative.CGWarpMouseCursorPosition(new() { X = screen.X, Y = screen.Y }) == 0;

  /// <summary>The pointer in top-left screen space, as <see cref="GetCursorPosition"/>.</summary>
  internal static Point? CursorPosition() {
    var nsEvent = CocoaRuntime.objc_getClass("NSEvent");
    if (nsEvent == 0)
      return null;

    var location = CocoaRuntime.SendPoint(nsEvent, CocoaRuntime.sel_registerName("mouseLocation"));
    var height = CocoaNative.CGDisplayPixelsHigh(CocoaNative.CGMainDisplayID());
    return new Point((int)Math.Round(location.X), (int)Math.Round(height - location.Y));
  }

  /// <inheritdoc/>
  public Size GetScreenSize() {
    var display = CocoaNative.CGMainDisplayID();
    return new((int)CocoaNative.CGDisplayPixelsWide(display), (int)CocoaNative.CGDisplayPixelsHigh(display));
  }

  /// <inheritdoc/>
  /// <remarks>
  /// CoreText, so the measurement is the one the platform would lay the text out with rather than a
  /// guess from character counts. A refusal falls back to the shared metric estimate instead of
  /// reporting zero, which would quietly collapse every layout that measures.
  /// </remarks>
  public Size MeasureText(string text, Font font) {
    if (text.Length == 0)
      return Size.Empty;

    return CocoaNative.TryMeasure(text, font, out var width, out var height)
        ? new((int)Math.Ceiling(width), (int)Math.Ceiling(height))
        : new((int)Math.Ceiling(text.Length * font.SizeInPoints * 0.6), (int)Math.Ceiling(font.SizeInPoints * 1.3));
  }

  /// <inheritdoc/>
  public unsafe byte[]? GetFontTable(Font font, string tag) {
    if (tag.Length != 4 || CocoaFontCache.FontFor(font) is not (not 0 and var face))
      return null;

    var name = (uint)(tag[0] << 24 | tag[1] << 16 | tag[2] << 8 | tag[3]);
    var data = CocoaNative.CTFontCopyTable(face, name, 0);
    if (data == 0)
      return null;

    try {
      var length = (int)CocoaNative.CFDataGetLength(data);
      return length <= 0 ? null : new ReadOnlySpan<byte>((void*)CocoaNative.CFDataGetBytePtr(data), length).ToArray();
    } finally {
      CocoaNative.CFRelease(data);
    }
  }

  /// <inheritdoc/>
  public IButtonPeer CreateButton() => new CocoaButtonPeer();

  /// <inheritdoc/>
  public ILabelPeer CreateLabel() => new CocoaLabelPeer();

  /// <inheritdoc/>
  public ITextBoxPeer CreateTextBox() => new CocoaTextBoxPeer();

  /// <inheritdoc/>
  /// <remarks>
  /// The promotions PRD §12 asks for that this backend can serve. A backend opts in by overriding —
  /// the factories are default-null interface methods — and offering one it cannot serve faithfully
  /// would be worse than declining, because the core would stop drawing the control that does work.
  /// All nine are now served. The last three needed arithmetic rather than wiring — a scroller holds a
  /// fraction where the toolkit holds a range, and a slider has no step model at all — so what each
  /// cannot express is refused in the peer and written down in <c>docs/backends.md</c> rather than
  /// approximated.
  /// </remarks>
  /// <inheritdoc/>
  /// <remarks><c>NSButton</c> draws its image and its title together, placed by <c>imagePosition</c>.</remarks>
  public bool ButtonRendersImageWithText => true;

  public ICheckBoxPeer CreateCheckBox() => new CocoaCheckBoxPeer();

  /// <inheritdoc/>
  public IRadioButtonPeer CreateRadioButton() => new CocoaRadioButtonPeer();

  /// <inheritdoc/>
  public IProgressBarPeer CreateProgressBar() => new CocoaProgressBarPeer();

  /// <inheritdoc/>
  public IGroupBoxPeer CreateGroupBox() => new CocoaGroupBoxPeer();

  /// <inheritdoc/>
  public IListBoxPeer CreateListBox() => new CocoaListBoxPeer();

  /// <inheritdoc/>
  public ILinkLabelPeer CreateLinkLabel() => new CocoaLinkLabelPeer();

  /// <inheritdoc/>
  public IComboBoxPeer CreateComboBox() => new CocoaComboBoxPeer();

  /// <inheritdoc/>
  public IScrollBarPeer CreateScrollBar(bool vertical) => new CocoaScrollBarPeer(vertical);

  /// <inheritdoc/>
  public ITrackBarPeer CreateTrackBar(bool vertical) => new CocoaTrackBarPeer(vertical);

  /// <inheritdoc/>
  public DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, IWindowPeer? owner = null) {
    var alert = CocoaRuntime.Allocate("NSAlert");
    if (alert != 0)
      alert = CocoaRuntime.SendPointer(alert, CocoaRuntime.sel_registerName("init"));

    if (alert == 0)
      return buttons == MessageBoxButtons.OK ? DialogResult.OK : DialogResult.Cancel;

    try {
      SetString(alert, "setMessageText:", caption.Length > 0 ? caption : text);
      if (caption.Length > 0)
        SetString(alert, "setInformativeText:", text);

      // NSAlertStyle: warning 0, informational 1, critical 2. Cocoa has no question style —
      // a dialog that asks something is informational there, and inventing an icon for it would
      // be less native, not more.
      CocoaRuntime.SendVoid(
          alert,
          CocoaRuntime.sel_registerName("setAlertStyle:"),
          icon switch { MessageBoxIcon.Error => 2, MessageBoxIcon.Warning => 0, _ => 1 });

      // Buttons are added in the platform's order: the default action first, which AppKit puts
      // at the right. The result is mapped by position rather than by comparing captions, so it
      // keeps working when these strings are localized.
      (string Title, DialogResult Result)[] choices = buttons switch {
        MessageBoxButtons.OKCancel => [("OK", DialogResult.OK), ("Cancel", DialogResult.Cancel)],
        MessageBoxButtons.YesNo => [("Yes", DialogResult.Yes), ("No", DialogResult.No)],
        MessageBoxButtons.YesNoCancel =>
            [("Yes", DialogResult.Yes), ("No", DialogResult.No), ("Cancel", DialogResult.Cancel)],
        MessageBoxButtons.RetryCancel => [("Retry", DialogResult.Retry), ("Cancel", DialogResult.Cancel)],
        MessageBoxButtons.AbortRetryIgnore =>
            [("Abort", DialogResult.Abort), ("Retry", DialogResult.Retry), ("Ignore", DialogResult.Ignore)],
        MessageBoxButtons.CancelTryContinue =>
            [("Try Again", DialogResult.TryAgain), ("Continue", DialogResult.Continue), ("Cancel", DialogResult.Cancel)],
        _ => [("OK", DialogResult.OK)],
      };

      foreach (var choice in choices)
        SetString(alert, "addButtonWithTitle:", choice.Title);

      // Both ways answer NSAlertFirstButtonReturn (1000) plus the button's index.
      var response = this.RunSheet(alert, SheetParent(owner)) ?? CocoaRuntime.SendInteger(alert, CocoaRuntime.sel_registerName("runModal"));
      var chosen = (int)(response - 1000);
      return (uint)chosen < (uint)choices.Length ? choices[chosen].Result : DialogResult.Cancel;
    } finally {
      CocoaRuntime.SendVoid(alert, CocoaRuntime.sel_registerName("release"));
    }
  }

  /// <summary>The file-system path behind an <c>NSURL</c>, or null.</summary>
  private static string? PathOf(nint url) {
    if (url == 0)
      return null;

    var path = CocoaRuntime.SendPointer(url, CocoaRuntime.sel_registerName("path"));
    var text = path == 0 ? null : CocoaNative.ReadString(path);
    return string.IsNullOrEmpty(text) ? null : text;
  }

  /// <summary>Sends a message taking one string, releasing the string afterwards.</summary>
  private static void SetString(nint target, string selector, string value) {
    var text = CocoaRuntime.NSString(value);
    if (text == 0)
      return;

    CocoaRuntime.SendVoid(target, CocoaRuntime.sel_registerName(selector), text);
    CocoaNative.CFRelease(text);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <para>
  /// <c>NSOpenPanel</c> for opening and choosing a folder, <c>NSSavePanel</c> for saving — the same
  /// object family the rest of the platform uses, so the sidebar, tags, recents and every keyboard
  /// habit come for free rather than being reimplemented badly.
  /// </para>
  /// <para>
  /// A panel can be run again after it answered, keeping its folder and selection, so a confirmed
  /// choice <see cref="FileDialogOptions.Validate"/> refuses runs it once more and the user carries on
  /// where they were. With an owner on screen the panel is a sheet on its window. The read-only box is
  /// the panel's accessory view. A save panel always asks
  /// before replacing a file and an open panel answers existing items only, which is what
  /// <see cref="HandledFileDialogFlags"/> reports. Help, pinned places, the interaction requirement,
  /// the legacy dialog and the compact save panel have no AppKit counterpart (docs/backends.md).
  /// </para>
  /// </remarks>
  public string[]? ShowFileDialog(in FileDialogOptions options) {
    var saving = options.Kind == FileDialogKind.Save;
    var folders = options.Kind == FileDialogKind.SelectFolder;
    var panel = CocoaRuntime.SendToClass(saving ? "NSSavePanel" : "NSOpenPanel", saving ? "savePanel" : "openPanel");
    if (panel == 0)
      return null;

    if (!string.IsNullOrEmpty(options.Title))
      SetString(panel, "setMessage:", options.Title);

    if (!string.IsNullOrEmpty(options.FileName))
      SetString(panel, "setNameFieldStringValue:", Path.GetFileName(options.FileName));

    if (!string.IsNullOrEmpty(options.InitialDirectory) && FileUrl(options.InitialDirectory) is var directory and not 0)
      CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setDirectoryURL:"), directory);

    CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setShowsHiddenFiles:"), options.Has(FileDialogFlags.ShowHiddenFiles));
    CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setCanCreateDirectories:"), !folders || options.Has(FileDialogFlags.ShowNewFolderButton));

    nint readOnly = 0;
    if (!saving) {
      CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setCanChooseFiles:"), !folders);
      CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setCanChooseDirectories:"), folders);
      CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setAllowsMultipleSelection:"), options.Multiselect);
      CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setResolvesAliases:"), folders || options.Has(FileDialogFlags.DereferenceLinks));

      if (!folders && options.Has(FileDialogFlags.ShowReadOnly) && ReadOnlyBox(options.Has(FileDialogFlags.ReadOnlyChecked)) is var box and not 0) {
        readOnly = box;
        CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setAccessoryView:"), box);
        CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setAccessoryViewDisclosed:"), true);
      }
    }

    while (true) {
      // NSModalResponseOK
      if ((this.RunSheet(panel, SheetParent(options.Owner)) ?? CocoaRuntime.SendInteger(panel, CocoaRuntime.sel_registerName("runModal"))) != 1)
        return null;

      if (ReadPanel(panel, !saving && options.Multiselect) is not { } paths)
        continue;

      if (options.Validate is { } validate) {
        if (validate(paths) is not { } accepted)
          continue;

        paths = accepted;
      }

      if (readOnly != 0)
        options.ReadOnlyCheckedChanged?.Invoke(CocoaRuntime.SendInteger(readOnly, CocoaRuntime.sel_registerName("state")) != 0);

      if (options.Has(FileDialogFlags.AddToRecent))
        NoteRecent(paths);

      return paths;
    }
  }

  /// <inheritdoc/>
  public FileDialogFlags HandledFileDialogFlags(in FileDialogOptions options) => options.Kind switch {
    FileDialogKind.Save => FileDialogFlags.OverwritePrompt,
    FileDialogKind.Open => FileDialogFlags.CheckFileExists | FileDialogFlags.CheckPathExists | FileDialogFlags.DereferenceLinks,
    _ => FileDialogFlags.None,
  };

  /// <summary>What a panel answered: every URL of an open panel with multiple selection, the one URL otherwise.</summary>
  private static string[]? ReadPanel(nint panel, bool multiple) {
    if (!multiple)
      return PathOf(CocoaRuntime.SendPointer(panel, CocoaRuntime.sel_registerName("URL"))) is { } single
          ? [single]
          : null;

    var urls = CocoaRuntime.SendPointer(panel, CocoaRuntime.sel_registerName("URLs"));
    if (urls == 0)
      return null;

    var count = (int)CocoaRuntime.SendInteger(urls, CocoaRuntime.sel_registerName("count"));
    var chosen = new List<string>(count);
    for (var i = 0; i < count; ++i)
      if (PathOf(CocoaRuntime.SendIndex(urls, CocoaRuntime.sel_registerName("objectAtIndex:"), i)) is { } path)
        chosen.Add(path);

    return chosen.Count > 0 ? [.. chosen] : null;
  }

  /// <summary>An autoreleased <c>NSURL</c> for a file-system path, or 0.</summary>
  private static nint FileUrl(string path) {
    var urls = CocoaRuntime.objc_getClass("NSURL");
    var text = CocoaRuntime.NSString(path);
    if (urls == 0 || text == 0)
      return 0;

    try {
      return CocoaRuntime.SendPointer(urls, CocoaRuntime.sel_registerName("fileURLWithPath:"), text);
    } finally {
      CocoaNative.CFRelease(text);
    }
  }

  /// <summary>The open panel's "Open as read-only" check box (<c>+[NSButton checkboxWithTitle:target:action:]</c>), or 0.</summary>
  private static nint ReadOnlyBox(bool isChecked) {
    var buttons = CocoaRuntime.objc_getClass("NSButton");
    var title = CocoaRuntime.NSString("Open as read-only");
    if (buttons == 0 || title == 0)
      return 0;

    try {
      var box = CocoaRuntime.SendPointer(buttons, CocoaRuntime.sel_registerName("checkboxWithTitle:target:action:"), title, 0, 0);
      if (box != 0)
        CocoaRuntime.SendVoid(box, CocoaRuntime.sel_registerName("setState:"), isChecked ? (nint)1 : 0);

      return box;
    } finally {
      CocoaNative.CFRelease(title);
    }
  }

  /// <summary>Adds confirmed paths to the application's recent documents (<c>NSDocumentController</c>).</summary>
  private static void NoteRecent(string[] paths) {
    var controller = CocoaRuntime.SendToClass("NSDocumentController", "sharedDocumentController");
    if (controller == 0)
      return;

    var note = CocoaRuntime.sel_registerName("noteNewRecentDocumentURL:");
    foreach (var path in paths)
      if (FileUrl(path) is var url and not 0)
        CocoaRuntime.SendVoid(controller, note, url);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <para>
  /// <c>NSColorPanel</c> is a shared, modeless panel: the platform keeps exactly one, shows it, and
  /// has no notion of being dismissed with an answer. What makes it fit this seam's blocking shape is
  /// a modal *session* — <c>beginModalSessionForWindow:</c> and <c>runModalSession:</c> — pumped
  /// until the panel is no longer on screen. <c>runModalForWindow:</c> would be the obvious call and
  /// the wrong one: it ends when something calls <c>stopModal</c>, and nothing on this panel ever
  /// does, because it has no button that means "done".
  /// </para>
  /// <para>
  /// Which is also why cancellation is inferred rather than reported. The panel has no OK and no
  /// Cancel, only a close box, so what is answered is the colour if the user changed it and nothing
  /// if they did not — the same outcome either reading would produce for any caller, since a dialog
  /// that hands back exactly what it was given has not changed anything.
  /// </para>
  /// </remarks>
  public Color? ShowColorDialog(Color color)
      => this.ShowColorDialog(new ColorDialogOptions { Color = color, Flags = ColorDialogFlags.AllowFullOpen });

  /// <inheritdoc/>
  /// <remarks>
  /// <see cref="ColorDialogFlags.FullOpen"/> opens the panel on its RGB sliders, the counterpart of
  /// the custom-colour editor. The panel's pickers are chosen per application before it first
  /// appears, so <see cref="ColorDialogFlags.AllowFullOpen"/> off cannot take them away here, and it
  /// has no Help button; every colour is solid and offered, so <see cref="ColorDialogFlags.AnyColor"/>
  /// and <see cref="ColorDialogFlags.SolidColorOnly"/> change nothing.
  /// </remarks>
  public Color? ShowColorDialog(in ColorDialogOptions options) {
    var color = options.Color;
    var panel = CocoaRuntime.SendToClass("NSColorPanel", "sharedColorPanel");
    if (panel == 0)
      return null;

    var colours = CocoaRuntime.objc_getClass("NSColor");
    var initial = colours == 0
        ? 0
        : CocoaRuntime.SendColor(
            colours,
            CocoaRuntime.sel_registerName("colorWithSRGBRed:green:blue:alpha:"),
            color.R / 255.0,
            color.G / 255.0,
            color.B / 255.0,
            1.0);

    // No alpha: the other two platforms' colour dialogs have none, and a channel one backend can
    // answer and two cannot is a difference an application would have to code around.
    CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setShowsAlpha:"), false);
    if (initial != 0)
      CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setColor:"), initial);

    // NSColorPanelModeRGB
    if (options.Has(ColorDialogFlags.FullOpen))
      CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setMode:"), (nint)1);

    if (!RunPanel(panel, SheetParent(options.Owner)))
      return null;

    var chosen = ReadColor(CocoaRuntime.SendPointer(panel, CocoaRuntime.sel_registerName("color")));
    return chosen is { } picked && !IsSameColor(picked, color) ? picked : null;
  }

  /// <summary>Whether two colours look the same: <see cref="Color"/>'s own equality tells <see cref="Color.Black"/> from the same colour without its name.</summary>
  /// <remarks>Without the alpha channel, which the panel does not offer.</remarks>
  internal static bool IsSameColor(Color a, Color b) => ((a.ToArgb() ^ b.ToArgb()) & 0xFFFFFF) == 0;

  /// <summary>Whether the font panel still holds what it opened with.</summary>
  internal static bool IsSameChoice(FontDialogResult a, FontDialogResult b) => a.Font == b.Font && IsSameColor(a.Color, b.Color);

  /// <summary>An <c>NSColor</c> as the toolkit's, converted to sRGB first, or null.</summary>
  /// <remarks>
  /// The conversion is not optional. A colour picked from the panel's crayons or its spectrum is in
  /// whatever space that picker works in, and asking such a colour for its red component does not
  /// convert it — it raises, because the component is not one it has.
  /// </remarks>
  private static Color? ReadColor(nint color) {
    if (color == 0)
      return null;

    var space = CocoaRuntime.SendToClass("NSColorSpace", "sRGBColorSpace");
    var converted = space == 0
        ? 0
        : CocoaRuntime.SendPointer(color, CocoaRuntime.sel_registerName("colorUsingColorSpace:"), space);

    if (converted == 0)
      return null;

    var red = CocoaRuntime.SendDouble(converted, CocoaRuntime.sel_registerName("redComponent"));
    var green = CocoaRuntime.SendDouble(converted, CocoaRuntime.sel_registerName("greenComponent"));
    var blue = CocoaRuntime.SendDouble(converted, CocoaRuntime.sel_registerName("blueComponent"));
    return Color.FromArgb(Channel(red), Channel(green), Channel(blue));
  }

  /// <summary>One component of a colour, as a byte.</summary>
  private static int Channel(double component) => (int)Math.Clamp(Math.Round(component * 255), 0, 255);

  /// <summary>
  /// Shows a shared panel, above the window <paramref name="parent"/> unless that is 0, and pumps events
  /// until the user closes it, answering whether it ever appeared; <paramref name="tick"/>, when given, runs every
  /// tenth of a second meanwhile.
  /// </summary>
  /// <remarks>
  /// The loop's exit condition is the panel's own visibility rather than the session's return value
  /// alone, because a panel with no "done" button never stops the session. A panel that refuses to
  /// appear ends the wait at once — a call that blocked forever on a window nobody can see is the one
  /// failure worse than answering as if cancelled, which is what this seam did before.
  /// </remarks>
  private bool RunPanel(nint panel, nint parent, Action? tick = null) {
    CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("makeKeyAndOrderFront:"), 0);
    if (!CocoaRuntime.SendBool(panel, CocoaRuntime.sel_registerName("isVisible")))
      return false;

    using var kept = CocoaLifetime.Keep(parent); // a handler may dispose the owner meanwhile
    AttachPanel(panel, parent);
    try {
      // The first tick comes at once: it sees the panel before the user can have changed anything.
      var clock = new System.Diagnostics.Stopwatch();
      this.RunSession(panel, () => {
        if (tick is not null && (!clock.IsRunning || clock.ElapsedMilliseconds >= 100)) {
          tick();
          clock.Restart();
        }

        return false; // the panel leaving the screen is what ends it
      });
    } finally {
      DetachPanel(panel);
    }

    return true;
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The font panel is run the same way, and read a different way. Changing a setting sends
  /// <c>changeFont:</c> up the responder chain, and only inside that message does <c>NSFontManager</c>'s
  /// <c>convertFont:</c> convert anything. The panel's own <c>panelConvertFont:</c> applies its settings to
  /// the font that was handed in at any time, which needs no target object and no responder of our own.
  /// </remarks>
  public Font? ShowFontDialog(Font font)
      => this.ShowFontDialog(new FontDialogOptions { Font = font, Color = Color.Black }) is { } chosen ? chosen.Font : null;

  /// <inheritdoc/>
  /// <remarks>
  /// <para>
  /// The panel's effects — underline, strikethrough, text colour — reach an application as
  /// <c>changeAttributes:</c> and can be read inside that message only, which <see cref="CocoaFontPanelEffects"/>
  /// takes as the panel's delegate. Underline and strikeout are read with
  /// <see cref="FontDialogFlags.ShowEffects"/>, the colour with <see cref="FontDialogFlags.ShowColor"/> as well.
  /// </para>
  /// <para>
  /// The panel applies as the user goes and has no Apply button, so with
  /// <see cref="FontDialogFlags.ShowApply"/> every change raises <see cref="FontDialogOptions.Apply"/>
  /// as it happens. <see cref="FontDialogFlags.FixedPitchOnly"/> cannot filter the panel's list; a
  /// proportional choice is refused with an alert and the panel opens again. The panel lists
  /// installed fonts only and has no Help button; the Windows font-list switches change nothing.
  /// </para>
  /// </remarks>
  public FontDialogResult? ShowFontDialog(in FontDialogOptions options) {
    var font = options.Font;
    var manager = CocoaRuntime.SendToClass("NSFontManager", "sharedFontManager");
    var initial = CocoaRuntime.NSFontOf(font);
    if (manager == 0 || initial == 0)
      return null;

    var apply = options.Has(FontDialogFlags.ShowApply) ? options.Apply : null;
    var effects = options.Has(FontDialogFlags.ShowEffects);
    var showColour = effects && options.Has(FontDialogFlags.ShowColor);
    var colour = options.Color;
    while (true) {
      CocoaRuntime.SendVoid(manager, CocoaRuntime.sel_registerName("setSelectedFont:isMultiple:"), initial, false);

      // fontPanel:YES creates the panel if there is not one yet.
      var panel = CocoaRuntime.SendBoolArgument(manager, CocoaRuntime.sel_registerName("fontPanel:"), true);
      if (panel == 0)
        return null;

      // What the untouched panel answers. Not the font asked for: one that is not installed opens as the system font.
      var opened = default(FontDialogResult?);
      var last = default(FontDialogResult?);
      var shown = default(FontDialogResult?);
      var chosen = default(FontDialogResult?);
      void Read() {
        if ((opened is not null && apply is null) || ReadFontPanel(panel, manager, initial, font, effects, showColour, colour) is not { } current || current == last)
          return;

        last = current;
        if (opened is null)
          opened = current;
        else
          apply?.Invoke(current);
      }

      CocoaFontPanelEffects.Begin(panel, font, colour, Read);
      try {
        if (!RunPanel(panel, SheetParent(options.Owner), () => {
              Read();
              var current = ReadFontPanel(panel, manager, initial, font, effects: true, showColour: true, colour);
              if (current == shown)
                return;

              shown = current; // a change of the font empties the panel's effects too
              CocoaFontPanelEffects.Show(manager);
            }))
          return null;

        Read();
        chosen = ReadFontPanel(panel, manager, initial, font, effects, showColour, colour);
      } finally {
        CocoaFontPanelEffects.End(panel);
      }

      if (chosen is null || opened is not { } untouched || IsSameChoice(chosen.Value, untouched))
        return null;

      if (options.Has(FontDialogFlags.FixedPitchOnly) && !IsFixedPitch(panel, initial)) {
        this.ShowMessageBox("Choose a fixed-pitch font.", "Font", MessageBoxButtons.OK, MessageBoxIcon.Warning, options.Owner);
        continue;
      }

      return chosen;
    }
  }

  /// <summary>
  /// What the font panel holds now: <c>panelConvertFont:</c> of the font handed in, with the underline,
  /// strikethrough and colour the dialog's attributes carry, each where it is asked for.
  /// </summary>
  private static FontDialogResult? ReadFontPanel(nint panel, nint manager, nint initial, Font font, bool effects, bool showColour, Color colour) {
    var chosen = CocoaRuntime.SendPointer(panel, CocoaRuntime.sel_registerName("panelConvertFont:"), initial);
    if (chosen == 0)
      return null;

    var family = CocoaRuntime.SendPointer(chosen, CocoaRuntime.sel_registerName("familyName"));
    var name = family == 0 ? font.Family : CocoaNative.ReadString(family);
    var size = CocoaRuntime.SendDouble(chosen, CocoaRuntime.sel_registerName("pointSize"));

    // NSFontTraitMask: italic is bit 0, bold bit 1 — the same pair the rich text box converts with.
    var traits = CocoaRuntime.SendPointer(manager, CocoaRuntime.sel_registerName("traitsOfFont:"), chosen);
    var style = font.Style & (FontStyle.Underline | FontStyle.Strikeout);
    if ((traits & 2) != 0)
      style |= FontStyle.Bold;
    if ((traits & 1) != 0)
      style |= FontStyle.Italic;

    var attributes = CocoaFontPanelEffects.Attributes;
    if (effects)
      style = (style & ~(FontStyle.Underline | FontStyle.Strikeout))
          | (HasLine(CocoaFontPanelEffects.Underline) ? FontStyle.Underline : FontStyle.Regular)
          | (HasLine(CocoaFontPanelEffects.Strikethrough) ? FontStyle.Strikeout : FontStyle.Regular);

    // The colour handed in stays as it is, name included, until another one is chosen.
    if (showColour && ReadColor(Attribute(attributes, CocoaFontPanelEffects.TextColor)) is { } picked && !IsSameColor(picked, colour))
      colour = picked;

    return new FontDialogResult(
        new Font(name.Length > 0 ? name : font.Family, size > 0 ? (float)size : font.SizeInPoints, style),
        colour);

    bool HasLine(string name)
        => Attribute(attributes, name) is var line and not 0 && CocoaRuntime.SendInteger(line, CocoaRuntime.sel_registerName("integerValue")) != 0;
  }

  /// <summary>One entry of an attribute dictionary by its key's string value, or 0.</summary>
  private static nint Attribute(nint attributes, string key) {
    var text = CocoaRuntime.NSString(key);
    if (text == 0)
      return 0;

    try {
      return CocoaRuntime.SendPointer(attributes, CocoaRuntime.sel_registerName("objectForKey:"), text);
    } finally {
      CocoaNative.CFRelease(text);
    }
  }

  /// <summary>Whether the panel's current choice is a fixed-pitch font.</summary>
  private static bool IsFixedPitch(nint panel, nint initial) {
    var chosen = CocoaRuntime.SendPointer(panel, CocoaRuntime.sel_registerName("panelConvertFont:"), initial);
    return chosen != 0 && CocoaRuntime.SendBool(chosen, CocoaRuntime.sel_registerName("isFixedPitch"));
  }

  /// <inheritdoc/>
  public IRichTextBoxPeer CreateRichTextBox() => new CocoaRichTextBoxPeer();

  /// <inheritdoc/>
  /// <remarks>WebKit.framework, loaded on first ask; every supported macOS has it.</remarks>
  public bool IsWebViewAvailable => CocoaWebViewPeer.IsAvailable;

  /// <inheritdoc/>
  /// <remarks>WebKit.framework's <c>CFBundleShortVersionString</c>.</remarks>
  public string? WebViewVersion => CocoaWebViewPeer.Version;

  /// <inheritdoc/>
  /// <remarks>A <c>WKWebView</c> (#134), or <see langword="null"/> — the placeholder — when it cannot be built.</remarks>
  public IWebViewPeer? CreateWebView() {
    if (!CocoaWebViewPeer.IsAvailable)
      return null;

    var peer = new CocoaWebViewPeer();
    if (peer.Handle != 0)
      return peer;

    peer.Dispose();
    return null;
  }

  /// <inheritdoc/>
  /// <remarks><c>NSPasteboard</c>: cleared, then the string written under the plain-text type.</remarks>
  public void SetClipboardText(string text) {
    var board = CocoaRuntime.SendToClass("NSPasteboard", "generalPasteboard");
    if (board == 0)
      return;

    CocoaRuntime.SendPointer(board, CocoaRuntime.sel_registerName("clearContents"));
    var value = CocoaRuntime.NSString(text);
    var type = CocoaRuntime.NSString("public.utf8-plain-text");
    if (value != 0 && type != 0)
      CocoaRuntime.SendVoid(board, CocoaRuntime.sel_registerName("setString:forType:"), value, type);

    if (value != 0)
      CocoaNative.CFRelease(value);
    if (type != 0)
      CocoaNative.CFRelease(type);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Not supported: macOS lets an application ask for sleep only through an Apple event to the system
  /// (<c>loginwindow</c>), which needs the Automation entitlement and the user's consent; always false.
  /// </remarks>
  public bool SetSuspendState(bool hibernate, bool force, bool disableWakeEvent) => false;

  /// <inheritdoc/>
  /// <inheritdoc/>
  /// <remarks><c>-[NSWorkspace openURL:]</c>: the default browser for a web address, the app that owns
  /// the document type for a <c>file:</c> URI.</remarks>
  public bool OpenUri(string uri) {
    ArgumentNullException.ThrowIfNull(uri);
    var workspace = CocoaRuntime.SendToClass("NSWorkspace", "sharedWorkspace");
    var urlClass = CocoaRuntime.objc_getClass("NSURL");
    if (workspace == 0 || urlClass == 0)
      return false;

    var text = CocoaRuntime.NSString(uri);
    if (text == 0)
      return false;

    try {
      var url = CocoaRuntime.SendPointer(urlClass, CocoaRuntime.sel_registerName("URLWithString:"), text);
      return url != 0 && CocoaRuntime.SendBool(workspace, CocoaRuntime.sel_registerName("openURL:"), url);
    } finally {
      CocoaNative.CFRelease(text);
    }
  }

  /// <inheritdoc/>
  public string? GetClipboardText() {
    var board = CocoaRuntime.SendToClass("NSPasteboard", "generalPasteboard");
    if (board == 0)
      return null;

    var type = CocoaRuntime.NSString("public.utf8-plain-text");
    if (type == 0)
      return null;

    try {
      var value = CocoaRuntime.SendPointer(board, CocoaRuntime.sel_registerName("stringForType:"), type);
      return value == 0 ? null : CocoaNative.ReadString(value);
    } finally {
      CocoaNative.CFRelease(type);
    }
  }

  /// <inheritdoc/>
  /// <summary>Work queued from any thread, drained by <see cref="Run"/> on the UI thread.</summary>
  private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _posted = new();

  /// <inheritdoc/>
  /// <remarks>
  /// A queue the loop drains rather than <c>dispatch_async</c> onto the main queue. Both work; this
  /// one keeps the ordering guarantee in managed code where it can be reasoned about, and needs no
  /// block trampoline — a block is an Objective-C object with a calling convention, which is exactly
  /// the sort of thing §2's rules exist to keep out.
  /// </remarks>
  public void Post(Action action) => _posted.Enqueue(action);

  /// <inheritdoc/>
  /// <inheritdoc/>
  /// <remarks>
  /// <para>
  /// The application has to be told it is a real one before a window will take the keyboard or appear
  /// in the Dock: a process launched from a terminal is <c>NSApplicationActivationPolicyProhibited</c>
  /// until <c>setActivationPolicy:</c> says otherwise, and a window shown before that is a window
  /// nobody can click.
  /// </para>
  /// <para>
  /// The loop pulls one event at a time with <c>nextEventMatchingMask:untilDate:inMode:dequeue:</c>
  /// rather than calling <c>[NSApp run]</c>, because the queue posted from other threads has to be
  /// drained between events and <c>run</c> never comes back to let that happen.
  /// </para>
  /// </remarks>
  public void Run(IWindowPeer? mainWindow) {
    var app = CocoaRuntime.SendToClass("NSApplication", "sharedApplication");
    if (app == 0)
      return;

    // NSApplicationActivationPolicyRegular
    CocoaRuntime.SendVoid(app, CocoaRuntime.sel_registerName("setActivationPolicy:"), 0);
    CocoaApplicationDelegate.Install(app);
    CocoaRuntime.SendVoid(app, CocoaRuntime.sel_registerName("finishLaunching"));
    CocoaRuntime.SendVoid(app, CocoaRuntime.sel_registerName("activateIgnoringOtherApps:"), true);
    mainWindow?.Show();

    _running = true;
    var nextEvent = CocoaRuntime.sel_registerName("nextEventMatchingMask:untilDate:inMode:dequeue:");
    var sendEvent = CocoaRuntime.sel_registerName("sendEvent:");
    var mode = CocoaRuntime.NSString("kCFRunLoopDefaultMode");
    var distantPast = CocoaRuntime.SendToClass("NSDate", "distantPast");

    while (_running) {
      using var turn = CocoaLifetime.Turn();
      var busy = this.RunPostedWork();
      if (!_dueTicks.IsEmpty && !InputWaits(app, nextEvent, distantPast, mode))
        busy |= this.RunDueTicks();

      var next = CocoaRuntime.SendEvent(app, nextEvent, unchecked((nint)ulong.MaxValue), distantPast, mode, true);
      this.LoopTurned(busy || next != 0);
      if (next == 0) {
        // Nothing waiting: yield rather than spin, so an idle application is not a busy one.
        System.Threading.Thread.Sleep(5);
        continue;
      }

      if (!Intercept(next))
        CocoaRuntime.SendVoid(app, sendEvent, next);
    }

    // The quit was this loop's (a login window's, say). Reset here and not at the next start: a window painted at once
    // raises Shown before its loop runs, and a dialog opened there would close itself.
    _quitting = false;
    if (mode != 0)
      CocoaNative.CFRelease(mode);
  }

  /// <summary>
  /// Runs whatever is waiting in the application's queue through one turn of this loop — the
  /// toolkit's interception first, then AppKit's own dispatch — and answers how many events it
  /// handled.
  /// </summary>
  /// <remarks>
  /// <para>
  /// Public because the loop is not always the thing turning. Work posted through <see cref="Post"/>
  /// runs <em>inside</em> <see cref="Run"/>, so for as long as one of those callbacks is executing
  /// the loop is not fetching events — and a caller that needs what it just asked for to have
  /// happened has to make this turn itself. That is what the macOS probe does: its checks are driven
  /// from a timer tick, which is exactly such a callback.
  /// </para>
  /// <para>
  /// It exists rather than the caller making the fetch-and-dispatch pair itself because that pair is
  /// not the whole of a turn. <see cref="Intercept"/> is where the toolkit stands ahead of AppKit —
  /// a popup's light dismiss and the text box's key seam both live there — so a caller that pumped
  /// with <c>nextEventMatchingMask:</c> and <c>sendEvent:</c> would be running the platform's half of
  /// the loop and skipping the toolkit's, which is precisely the half a check would be trying to
  /// exercise.
  /// </para>
  /// </remarks>
  /// <param name="limit">How many events to take at most, so a caller cannot spin here forever:
  /// dispatching one event can produce another.</param>
  public int PumpEvents(int limit = 64) {
    var app = CocoaRuntime.SendToClass("NSApplication", "sharedApplication");
    var distantPast = CocoaRuntime.SendToClass("NSDate", "distantPast");
    var mode = CocoaRuntime.NSString("kCFRunLoopDefaultMode");
    if (app == 0 || mode == 0)
      return 0;

    var nextEvent = CocoaRuntime.sel_registerName("nextEventMatchingMask:untilDate:inMode:dequeue:");
    var sendEvent = CocoaRuntime.sel_registerName("sendEvent:");
    var handled = 0;

    try {
      for (; handled < limit; ++handled) {
        using var turn = CocoaLifetime.Turn();
        var next = CocoaRuntime.SendEvent(app, nextEvent, unchecked((nint)ulong.MaxValue), distantPast, mode, true);
        if (next == 0)
          break;

        if (!Intercept(next))
          CocoaRuntime.SendVoid(app, sendEvent, next);
      }
    } finally {
      CocoaNative.CFRelease(mode);
    }

    return handled;
  }

  /// <summary>
  /// Offers an event to the toolkit before AppKit dispatches it, answering whether it was consumed.
  /// </summary>
  /// <remarks>
  /// <para>
  /// The application's message filters see it first, as the Windows Forms loop offers them every message
  /// (<see cref="CocoaMessageFilter"/>); a modal session offers only the presses and keys it peeks at. The open
  /// popups get the next refusal. A press outside the deepest one closes it and is swallowed,
  /// which is what a pointer grab would do on the platforms that take one. The text box comes after
  /// them, for the reason <see cref="CocoaTextBoxPeer.InterceptKey"/> gives: this is the only
  /// place on this platform that stands ahead of the editor's own handling, so a key the toolkit
  /// consumes is one that is never sent on. Any other focused widget is offered its keys the same way. What nobody
  /// consumed may still be an editing shortcut (<see cref="CocoaEditingKeys"/>).
  /// </para>
  /// <para>
  /// One method rather than a pair of calls at the site that made them, because there are two sites
  /// now: a modal session dispatches its own events, so <see cref="RunModal"/> has to make the same
  /// offer or a dialog becomes a place where popups do not close.
  /// </para>
  /// <para>
  /// A window being moved by the user looks first, without consuming anything: the left mouse-up is
  /// what ends its move (#162).
  /// </para>
  /// </remarks>
  private static bool Intercept(nint theEvent) {
    try {
      using var held = CocoaLifetime.Hold(); // the interceptions use the responder and its window after the handlers they run
      CocoaWindowPeer.ObserveEvent(theEvent);
      return CocoaMessageFilter.Filter(theEvent) || CocoaPopupPeer.Intercept(theEvent) || CocoaWindowPeer.InterceptHelp(theEvent) || CocoaTextBoxPeer.InterceptKey(theEvent)
          || CocoaControlPeer.InterceptWidgetKey(theEvent) || CocoaEditingKeys.Intercept(theEvent);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      // A handler the interception ran threw: reported like one from a callback, and the event consumed.
      Application.OnNativeCallbackException(exception);
      return true;
    }
  }

  /// <summary>
  /// The managed half of a loop turn: the posted actions (<c>BeginInvoke</c>, <c>await</c>
  /// continuations) and the gesture poll; timers tick in <see cref="RunDueTicks"/>. Each action that throws is reported on its own, so the rest
  /// of the queue still runs, as an exception from a Windows Forms message does. Answers whether any
  /// action ran.
  /// </summary>
  internal bool RunPostedWork() {
    var busy = false;
    while (_posted.TryDequeue(out var action)) {
      busy = true;
      try {
        action();
      } catch (Exception exception) {
        Application.OnNativeCallbackException(exception);
      }
    }

    try {
      CocoaWindowPeer.PollGestures();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return busy;
  }

  /// <summary>The timers with a tick waiting, each at most once.</summary>
  private readonly System.Collections.Concurrent.ConcurrentQueue<CocoaTimerPeer> _dueTicks = new();

  /// <summary>Has <paramref name="timer"/> tick when the loop gets to it; called on a pool thread.</summary>
  internal void PostTick(CocoaTimerPeer timer) => _dueTicks.Enqueue(timer);

  /// <summary>
  /// The timers' part of a loop turn: one tick of every timer that is due, as Windows has a <c>WM_TIMER</c> wait at
  /// most once per timer. A tick that falls due meanwhile is the next turn's, so a handler slower than its interval
  /// does not keep the loop from the events. Answers whether anything ticked.
  /// </summary>
  internal bool RunDueTicks() {
    var due = _dueTicks.Count;
    for (var i = 0; i < due && _dueTicks.TryDequeue(out var timer); ++i)
      try {
        timer.RunTick();
      } catch (Exception exception) {
        Application.OnNativeCallbackException(exception);
      }

    return due != 0;
  }

  /// <summary>
  /// Whether a key or a mouse button waits in the queue. A tick lets those go first, as <c>WM_TIMER</c> does on Windows:
  /// one that moved the focus would otherwise send a key pressed before it to another control (#1094).
  /// </summary>
  private static bool InputWaits(nint app, nint nextEvent, nint distantPast, nint mode)
    => CocoaRuntime.SendEvent(app, nextEvent, _KeysAndButtons, distantPast, mode, false) != 0;

  /// <summary>Keys and mouse buttons going down or up, as an <c>NSEventMask</c>.</summary>
  private const nint _KeysAndButtons = (1 << 1) | (1 << 2) | (1 << 3) | (1 << 4) | (1 << 10) | (1 << 11) | (1 << 25) | (1 << 26);

  private volatile bool _running;

  /// <summary>Whether something has asked the application to stop, which also ends any modal.</summary>
  /// <remarks>
  /// Separate from <see cref="_running"/> on purpose. That flag says the loop is turning, and it is
  /// false both before <see cref="Run"/> starts and after it ends — so a modal dialog reading it
  /// would close itself instantly when one is shown from an application that never called
  /// <see cref="Run"/> at all. This one only goes true because somebody said so, until the loop it ends has returned.
  /// </remarks>
  private volatile bool _quitting;

  /// <inheritdoc/>
  /// <inheritdoc/>
  public void Quit() {
    _quitting = true;
    _running = false;
  }

  /// <summary>
  /// Blocks on a window until it closes, withholding events from the rest of the application while
  /// it is up. This is what <see cref="IWindowPeer.RunModal"/> is.
  /// </summary>
  /// <remarks>
  /// <para>
  /// A modal <em>session</em> rather than <c>runModalForWindow:</c>, which is the obvious call and
  /// the wrong one twice over. It does not come back until something calls <c>stopModal</c>, and
  /// nothing here does — a form closes, it does not stop a modal it knows nothing about — and while
  /// it is inside, this loop is not: the queue <see cref="Post"/> fills would stop being drained, so
  /// every timer tick and every piece of cross-thread work an application does would stall for as
  /// long as the dialog was open. The session is the shape that lets the pumping stay here, which is
  /// the same reason the colour and font panels are run this way.
  /// </para>
  /// <para>
  /// Three things end it, and the first is the one that matters: the window is gone. A dialog closed
  /// with its own close box tells the toolkit nothing — the window delegate does not answer <c>windowShouldClose:</c> —
  /// so the flag the peer sets when the core closes it cannot be the only exit, or a user dismissing
  /// a dialog by its red button would hang the application. <c>isVisible</c> is asked as well, which
  /// covers both. Quitting ends it too, so a session cannot outlive the application that owns it.
  /// </para>
  /// <para>
  /// The session dispatches its own events, which used to mean this loop never saw them: the two
  /// interceptions <see cref="Run"/> makes — light dismiss and the text box's key seam — did not run
  /// inside a dialog, so a toolkit popup opened from one stayed up because the press that should
  /// have closed it went straight to whatever was underneath. The queue is therefore looked at
  /// before each turn of the session and <em>not</em> taken from: whatever
  /// <see cref="Intercept"/> consumes is then removed, and everything the toolkit does not want is
  /// left exactly where the session expects to find it. That keeps modality AppKit's — the
  /// alternatives were re-implementing it by hand or making every popup a child window of the dialog
  /// — while there is still only one place the toolkit stands ahead of the platform.
  /// </para>
  /// </remarks>
  internal void RunModal(CocoaWindowPeer peer) => this.RunSession(peer.Handle, () => peer.IsClosed);

  /// <summary>Pumps a modal session on <paramref name="window"/> until <paramref name="ended"/>, it is off screen or the application quits.</summary>
  private void RunSession(nint window, Func<bool> ended) {
    var app = CocoaRuntime.SendToClass("NSApplication", "sharedApplication");
    var visible = CocoaRuntime.sel_registerName("isVisible");
    if (app == 0 || window == 0 || !CocoaRuntime.SendBool(window, visible))
      return; // a window nobody can see is not something to block on

    using var kept = CocoaLifetime.Keep(window); // the session ends after the handler that disposed it
    var session = CocoaRuntime.SendPointer(app, CocoaRuntime.sel_registerName("beginModalSessionForWindow:"), window);
    if (session == 0)
      return;

    var mode = CocoaRuntime.NSString("kCFRunLoopDefaultMode");

    try {
      // NSModalResponseContinue
      const nint running = -1002;
      var run = CocoaRuntime.sel_registerName("runModalSession:");

      while (!_quitting && !ended()) {
        using var turn = CocoaLifetime.Turn();
        // Ahead of the session's turn, so a press the toolkit wants is gone before the session
        // can dispatch it to whatever sits behind the popup it should have closed.
        InterceptPending(app, mode);

        if (CocoaRuntime.SendInteger(app, run, session) != running
            || !CocoaRuntime.SendBool(window, visible))
          break;

        // The reason this is a session at all. A dialog is not a pause in the application:
        // its timers still tick and its background work still comes home, and both arrive
        // through these queues. The session has handled the waiting input by now.
        this.RunPostedWork();
        this.RunDueTicks();
        System.Threading.Thread.Sleep(5); // the session returns at once when the queue is empty
      }
    } finally {
      CocoaRuntime.SendVoid(app, CocoaRuntime.sel_registerName("endModalSession:"), session);
      if (mode != 0)
        CocoaNative.CFRelease(mode);
    }
  }

  /// <summary>
  /// Offers whatever is at the head of the queue to <see cref="Intercept"/>, taking out only what
  /// the toolkit consumed.
  /// </summary>
  /// <remarks>
  /// <para>
  /// Peeked rather than dequeued, which is the whole of the design. Taking an event out and putting
  /// the unwanted ones back would reorder the queue and hand this method AppKit's job of deciding
  /// which window may have them; leaving them alone means the session still sees the same queue it
  /// always did, in the same order, and the only events that vanish are the ones the toolkit
  /// swallowed on purpose.
  /// </para>
  /// <para>
  /// The mask is what makes looking at the head of the queue enough. Asking for any event at all
  /// answers with whatever happens to be first, and the first thing before a press is the pointer
  /// moving to where it is about to press — so a peek that stopped there never saw the press behind
  /// it, and the session dispatched both. Asking only for the four event types the toolkit can
  /// consume skips past everything else without disturbing it, which is the same thing an
  /// <c>NSButton</c>'s own tracking loop does when it waits for a release.
  /// </para>
  /// </remarks>
  private static void InterceptPending(nint app, nint mode) {
    var next = CocoaRuntime.sel_registerName("nextEventMatchingMask:untilDate:inMode:dequeue:");
    var distantPast = CocoaRuntime.SendToClass("NSDate", "distantPast");

    for (var i = 0; i < 16; ++i) {
      var pending = CocoaRuntime.SendEvent(app, next, _Interceptable, distantPast, mode, false);
      if (pending == 0)
        break;

      // A key goes to the key window, which the session lets through anyway. It is taken out before it is offered: a
      // list it opens reads the queue itself and would find it again. Dispatching it here offers every key once.
      if ((int)CocoaRuntime.SendInteger(pending, CocoaRuntime.sel_registerName("type")) is 10 or 11) {
        CocoaRuntime.SendEvent(app, next, _Interceptable, distantPast, mode, true);
        if (!Intercept(pending))
          CocoaRuntime.SendVoid(app, CocoaRuntime.sel_registerName("sendEvent:"), pending);
        continue;
      }

      if (!Intercept(pending))
        break;

      CocoaRuntime.SendEvent(app, next, _Interceptable, distantPast, mode, true);
    }
  }

  /// <summary>
  /// The events <see cref="Intercept"/> can consume, as an <c>NSEventMask</c>: a left, right or
  /// other mouse press, and a key going down or up.
  /// </summary>
  /// <remarks>A mask bit is one shifted by the event's own type, which is how AppKit spells this.</remarks>
  private const nint _Interceptable = (1 << 1) | (1 << 3) | (1 << 10) | (1 << 11) | (1 << 25);
}
