using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends;

/// <summary>
/// A platform toolkit binding. One implementation exists per windowing system (Win32, GTK, Cocoa …);
/// each is a thin, reflection-free P/Invoke layer so the whole stack stays trim- and AOT-friendly.
/// The core never talks to a native API directly — it creates peers through this factory and drives
/// the platform event loop through <see cref="Run"/>.
/// </summary>
public interface IPlatformBackend {
  /// <summary>A short, stable identifier used in diagnostics (for example <c>"Win32"</c>).</summary>
  string Name { get; }

  /// <summary>
  /// Whether this backend can run on the current OS. The registry uses it to pick a backend; a
  /// backend compiled into an app for another platform simply reports <see langword="false"/>.
  /// </summary>
  bool IsSupported { get; }

  /// <summary>The native theme (colors, font, metrics) owner-drawn controls paint with.</summary>
  ITheme Theme { get; }

  /// <summary>
  /// Raised after the desktop theme changes (light/dark switch, accent or system-color change,
  /// high-contrast toggle). By the time it fires, <see cref="Theme"/> already serves the fresh
  /// values; realized owner-drawn controls re-read it and repaint.
  /// </summary>
  event EventHandler? ThemeChanged;

  /// <summary>Requests dark or light native chrome for an explicit application theme.
  /// A null value restores the desktop appearance.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetApplicationAppearance(bool? dark) { }
#else
  void SetApplicationAppearance(bool? dark);
#endif

  /// <summary>
  /// The ratio of device pixels to logical (96-DPI) pixels on the primary monitor — 1.0 at 100%,
  /// 1.5 at 150%, and so on. The groundwork for per-monitor DPI awareness: callers map logical
  /// lengths through it (see <see cref="Control.LogicalToDevice(int)"/>); per-monitor rescale on
  /// window move is tracked separately in <c>docs/PRD.md</c> §8.
  /// </summary>
  double GetDpiScale();

  /// <summary>Creates an unrealized top-level window peer.</summary>
  IWindowPeer CreateWindow();

  /// <summary>Creates an unrealized push-button peer.</summary>
  IButtonPeer CreateButton();

  /// <summary>Creates an unrealized static-text peer.</summary>
  ILabelPeer CreateLabel();

  /// <summary>Creates an unrealized text-input peer.</summary>
  ITextBoxPeer CreateTextBox();

  /// <summary>Creates an unrealized rich-text-editor peer.</summary>
  IRichTextBoxPeer CreateRichTextBox();

  /// <summary>Creates an unrealized owner-draw canvas peer (the surface all custom controls use).</summary>
  ICanvasPeer CreateCanvas();

  /// <summary>
  /// Creates a native check-box peer, or <see langword="null"/> to decline — which is the default, so a
  /// backend opts in by overriding rather than being broken by a new member. Declining leaves the
  /// control on its owner-drawn path (PRD §12).
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  ICheckBoxPeer? CreateCheckBox() => null;
#else
  ICheckBoxPeer? CreateCheckBox();
#endif

  /// <summary>
  /// Whether this backend's button widget can render an image <em>and</em> a caption on one face.
  /// </summary>
  /// <remarks>
  /// A capability question rather than a rendering rule, because the answer differs per platform and
  /// only the backend knows it: GTK places the image beside the label
  /// (<c>gtk_button_set_image</c>), AppKit has <c>imagePosition</c>, and a classic Win32
  /// <c>BUTTON</c> renders the bitmap alone and drops the caption outright. A backend that says yes
  /// keeps the widget, which is faster than painting and is what makes the control feel native;
  /// only the one that says no falls back to the owner-drawn face (PRD §12). Defaulting to
  /// <see langword="false"/> keeps a backend that has not been asked this question correct rather
  /// than silently dropping half of what it was told to show.
  /// </remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool ButtonRendersImageWithText => false;
#else
  bool ButtonRendersImageWithText { get; }
#endif

  /// <summary>Creates a native progress-indicator peer, or <see langword="null"/> to decline (PRD §12).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IProgressBarPeer? CreateProgressBar() => null;
#else
  IProgressBarPeer? CreateProgressBar();
#endif

  /// <summary>Creates a native slider peer, or <see langword="null"/> to decline (PRD §12).</summary>
  /// <param name="vertical">Whether the slider runs vertically; GTK fixes this at construction.</param>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  ITrackBarPeer? CreateTrackBar(bool vertical) => null;
#else
  ITrackBarPeer? CreateTrackBar(bool vertical);
#endif

  /// <summary>Creates a native radio-button peer, or <see langword="null"/> to decline (PRD §12).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IRadioButtonPeer? CreateRadioButton() => null;
#else
  IRadioButtonPeer? CreateRadioButton();
#endif

  /// <summary>Creates a native scroll-bar peer, or <see langword="null"/> to decline (PRD §12).</summary>
  /// <param name="vertical">Whether the bar runs vertically; both platforms fix this at construction.</param>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IScrollBarPeer? CreateScrollBar(bool vertical) => null;
#else
  IScrollBarPeer? CreateScrollBar(bool vertical);
#endif

  /// <summary>Creates a native caption-frame peer, or <see langword="null"/> to decline (PRD §12).</summary>
  /// <remarks>The peer hosts the control's children itself; see <see cref="IGroupBoxPeer"/> for why.</remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IGroupBoxPeer? CreateGroupBox() => null;
#else
  IGroupBoxPeer? CreateGroupBox();
#endif

  /// <summary>Creates a native drop-down-list peer, or <see langword="null"/> to decline (PRD §12).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IComboBoxPeer? CreateComboBox() => null;
#else
  IComboBoxPeer? CreateComboBox();
#endif

  /// <summary>Creates a native string-list peer, or <see langword="null"/> to decline (PRD §12).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IListBoxPeer? CreateListBox() => null;
#else
  IListBoxPeer? CreateListBox();
#endif

  /// <summary>Creates a native hyperlink peer, or <see langword="null"/> to decline (PRD §12).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  ILinkLabelPeer? CreateLinkLabel() => null;
#else
  ILinkLabelPeer? CreateLinkLabel();
#endif

  /// <summary>
  /// Whether this backend can host a browser engine right now — the engine library is present and its
  /// runtime installed. Cheap enough to ask before creating a <see cref="WebView"/>; defaults to
  /// <see langword="false"/>, so a backend without an engine needs no code to report that.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool IsWebViewAvailable => false;
#else
  bool IsWebViewAvailable { get; }
#endif

  /// <summary>
  /// Creates a browser-engine peer, or <see langword="null"/> when there is no engine — the default. A
  /// <see langword="null"/> makes the <see cref="WebView"/> realize as its themed placeholder.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IWebViewPeer? CreateWebView() => null;
#else
  IWebViewPeer? CreateWebView();
#endif

  /// <summary>
  /// The version of the browser engine a <see cref="WebView"/> would host (WebView2's browser version, WebKitGTK's,
  /// WebKit.framework's), or <see langword="null"/> when there is none or it cannot tell. Defaults to
  /// <see langword="null"/>.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  string? WebViewVersion => null;
#else
  string? WebViewVersion { get; }
#endif

  /// <summary>Creates a hidden light-dismiss popup surface peer (drop-downs, menus, tooltips).</summary>
  /// <param name="owner">
  /// The top-level window the surface belongs to, or <see langword="null"/> when none is known.
  /// A floating surface is a separate native window, and a platform that is not told which window
  /// owns it treats it as an unrelated application window: it cannot anchor it to the owner (X11
  /// warns "temporary window without parent, application will not be able to position it on
  /// screen"), and it marks the owner inactive while the surface is up, so opening an application's
  /// own menu greys out the window behind it. Naming the owner is what makes a drop-down land where
  /// it was asked to and leaves its window looking focused.
  /// </param>
  IPopupPeer CreatePopup(IWindowPeer? owner);

  /// <summary>Creates a native image from 32-bit ARGB pixels (row-major, length = width * height).</summary>
  IImage CreateImage(int width, int height, ReadOnlySpan<int> argb);

  /// <summary>
  /// The platform's own icon for <paramref name="icon"/> at <paramref name="size"/> pixels square — what
  /// <see cref="Drawing.SystemIcons"/> answers: Win32 <c>LoadIcon</c>, the GTK icon theme, the Cocoa system
  /// images. <see langword="null"/> where the platform has none; <see cref="Drawing.SystemIcons"/> then draws a glyph.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IImage? GetSystemIcon(SystemIcon icon, int size) => null;
#else
  IImage? GetSystemIcon(SystemIcon icon, int size);
#endif

  /// <summary>
  /// The icon the platform shows for the file at <paramref name="path"/> (a full path to an existing file) at
  /// <paramref name="size"/> pixels square — what <see cref="IImage.ExtractAssociatedIcon"/> answers: Win32
  /// <c>ExtractAssociatedIconW</c>, the GIO content-type icon on GTK, <c>-[NSWorkspace iconForFile:]</c> on Cocoa;
  /// <see langword="null"/> where the platform has none.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IImage? GetFileIcon(string path, int size) => null;
#else
  IImage? GetFileIcon(string path, int size);
#endif

  /// <summary>
  /// Creates an off-screen bitmap of <paramref name="width"/> × <paramref name="height"/> pixels, filled
  /// with <paramref name="background"/>, that can be drawn on through
  /// <see cref="IBitmapSurface.Graphics"/>, drawn as an image and read back as ARGB pixels. The surface
  /// is opaque; see <see cref="IBitmapSurface"/>. The default throws, so a backend that predates the
  /// member keeps compiling.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative, or the bitmap is too large.</exception>
  /// <exception cref="ArgumentException"><paramref name="background"/> is not fully opaque.</exception>
  /// <exception cref="NotSupportedException">The backend has no off-screen surfaces.</exception>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IBitmapSurface CreateBitmapSurface(int width, int height, Color background)
      => throw new NotSupportedException($"The {this.Name} backend has no off-screen bitmap surfaces.");
#else
  IBitmapSurface CreateBitmapSurface(int width, int height, Color background);
#endif

  /// <summary>
  /// A surface that draws on a realized control's window at once, outside its paint, for
  /// <see cref="Control.CreateGraphics"/>; the platform's next repaint of the window erases what it drew.
  /// When the surface is <see cref="IDisposable"/>, disposing it releases what it holds (Win32's device
  /// context). <see langword="null"/> (the default) means the platform draws only inside a paint, as GTK 3
  /// and Cocoa do; the control then replays the drawing over its own painting.
  /// </summary>
  /// <param name="peer">The control's peer.</param>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IGraphics? CreateWindowGraphics(IControlPeer peer) => null;
#else
  IGraphics? CreateWindowGraphics(IControlPeer peer);
#endif

  /// <summary>
  /// Reads the on-screen colour at a screen point — the eyedropper's source. Returns
  /// <see cref="Color.Empty"/> when the platform cannot sample the screen (Wayland forbids reading
  /// other surfaces, the placeholder backends do not implement it), so a caller falls back gracefully.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  Color SampleScreenPixel(Point screen) => Color.Empty;
#else
  Color SampleScreenPixel(Point screen);
#endif

  /// <summary>
  /// The pointer's current position in screen coordinates (top-left origin, the space
  /// <see cref="Control.PointToScreen"/> maps into), or <see langword="null"/> when the platform
  /// cannot report it — the default, so a backend that predates the member keeps compiling.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  Point? GetCursorPosition() => null;
#else
  Point? GetCursorPosition();
#endif

  /// <summary>
  /// Moves the pointer to <paramref name="screen"/> (screen coordinates, as <see cref="GetCursorPosition"/>). Returns
  /// whether the platform moved it; the default cannot, so a backend that predates the member keeps compiling.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool SetCursorPosition(Point screen) => false;
#else
  bool SetCursorPosition(Point screen);
#endif

  /// <summary>
  /// Confines the pointer to <paramref name="screen"/> (screen coordinates), or frees it for <see langword="null"/>.
  /// Returns whether the platform confines it; the default cannot.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool SetCursorClip(Rectangle? screen) => false;
#else
  bool SetCursorClip(Rectangle? screen);
#endif

  /// <summary>The rectangle the platform confines the pointer to, or <see langword="null"/> when it cannot tell (the default).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  Rectangle? GetCursorClip() => null;
#else
  Rectangle? GetCursorClip();
#endif

  /// <summary>
  /// Whether the user lets applications animate their client area — <see langword="false"/> when a
  /// reduced-motion preference is set — or <see langword="null"/> when the platform cannot tell (the
  /// default, so a backend that predates the member keeps compiling). Read it through
  /// <see cref="SystemInformation.ClientAreaAnimation"/>.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool? ClientAreaAnimation => null;
#else
  bool? ClientAreaAnimation { get; }
#endif

  /// <summary>
  /// Whether the application runs in a remote session — a Windows remote desktop, an X display reached
  /// over SSH or the network — or <see langword="null"/> when the platform cannot tell (the default).
  /// <see cref="Application.AutoRenderingMode"/> reads it to choose <see cref="RenderingMode.Lite"/>.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool? IsRemoteSession => null;
#else
  bool? IsRemoteSession { get; }
#endif

  /// <summary>
  /// Tells the backend that <see cref="Application.RenderingMode"/> switched to or from
  /// <see cref="RenderingMode.Lite"/>: turn decorative anti-aliasing off and skip an off-screen buffer of
  /// its own where the platform already buffers. The default does nothing.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetLiteRendering(bool lite) { }
#else
  void SetLiteRendering(bool lite);
#endif

  /// <summary>Plays the platform's alert sound — the one a text field makes when it refuses a key. Nothing
  /// where the platform has none.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void Beep() { }
#else
  void Beep();
#endif

  /// <summary>Creates a stopped UI-thread timer peer.</summary>
  ITimerPeer CreateTimer();

  /// <summary>
  /// Creates a hidden tray/status-area icon peer. Backends whose platform has no supported tray
  /// surface throw <see cref="NotSupportedException"/> — honestly, at creation time — rather than
  /// silently dropping the icon.
  /// </summary>
  INotifyIconPeer CreateNotifyIcon();

  /// <summary>
  /// The pixel size of the primary screen. The core uses it to place forms whose
  /// <see cref="Form.StartPosition"/> asks for centering — the policy stays platform-agnostic and
  /// the peers only ever see the resulting bounds.
  /// </summary>
  Size GetScreenSize();

  /// <summary>
  /// Measures the pixel size <paramref name="text"/> would occupy in <paramref name="font"/>, without
  /// needing a paint surface — the seam auto-sizing controls use before and between paints. Uses the
  /// same native text engine as <see cref="IGraphics.MeasureText"/>, so both agree.
  /// </summary>
  /// <remarks>
  /// The size is in device pixels at the scale <see cref="GetDpiScale"/> reports — the scale text is
  /// drawn at — so a caller lays measured text out in the same units it paints in and never multiplies
  /// by the scale itself. Layout lengths a caller designs at 96 DPI are what it scales.
  /// </remarks>
  Size MeasureText(string text, Font font);

  /// <summary>
  /// The size an auto-sized <see cref="Label"/>'s caption asks for: <see cref="MeasureText"/> plus the
  /// room the platform's label text engine keeps either side of it. The default is
  /// <see cref="MeasureText"/>. Win32 answers the measure Windows Forms' <c>Label</c> takes
  /// (<c>TextRenderer</c> without <c>NoPadding</c>), whose glyph-overhang margins make a caption 7 px
  /// wider than its extent in Segoe UI 9 pt (#653).
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  Size MeasureLabelText(string text, Font font) => this.MeasureText(text, font);
#else
  Size MeasureLabelText(string text, Font font);
#endif

  /// <summary>
  /// A copy of one table of the font file the platform draws <paramref name="font"/> with, by its four-letter
  /// OpenType <paramref name="tag"/> (<c>glyf</c>, <c>OS/2</c>, <c>CFF </c> with its blank): for a caller that needs
  /// the design metrics or the outlines themselves, as text turned into a path does. <see langword="null"/> when the
  /// font has no such table or the platform does not hand it out.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  byte[]? GetFontTable(Font font, string tag) => null;
#else
  byte[]? GetFontTable(Font font, string tag);
#endif

  /// <summary>
  /// The names of the installed font families that have outlines, sorted; those <see cref="AddFont"/> added are not
  /// among them. Empty where the platform lists none.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IReadOnlyList<string> GetFontFamilies() => [];
#else
  IReadOnlyList<string> GetFontFamilies();
#endif

  /// <summary>
  /// Lends the application a font it brings along: until the process ends, <see cref="Font"/>s of the family names in
  /// <paramref name="file"/> are drawn with it, and no other application sees it.
  /// </summary>
  /// <param name="file">The font file, a collection included.</param>
  /// <param name="path">Where the file lies, or <see langword="null"/> for one that is in memory only.</param>
  /// <returns>Whether the platform took it.</returns>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool AddFont(byte[] file, string? path) => false;
#else
  bool AddFont(byte[] file, string? path);
#endif

  /// <summary>
  /// Shows the platform's native message box, application-modal, and blocks until the user picks a
  /// button. With an <paramref name="owner"/> the box is owned by (transient to) that window.
  /// Returns which button was pressed.
  /// </summary>
  DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, IWindowPeer? owner = null);

  /// <summary>
  /// Creates the platform's own task dialog (Win32 <c>TaskDialogIndirect</c>), or returns
  /// <see langword="null"/> where the platform has none, and <see cref="TaskDialog"/> composes one
  /// from the toolkit's controls.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  ITaskDialogPeer? CreateTaskDialog() => null;
#else
  ITaskDialogPeer? CreateTaskDialog();
#endif

  /// <summary>
  /// Shows the platform's native file, save or folder dialog, application-modal. Returns the chosen
  /// absolute path(s) — one element unless <see cref="FileDialogOptions.Multiselect"/> — or
  /// <see langword="null"/> when the user cancelled.
  /// </summary>
  string[]? ShowFileDialog(in FileDialogOptions options);

  /// <summary>
  /// Shows the platform's native color picker preselecting <paramref name="color"/>,
  /// application-modal. Returns the chosen color, or <see langword="null"/> when cancelled.
  /// </summary>
  Color? ShowColorDialog(Color color);

  /// <summary>
  /// Shows the platform's native font picker preselecting <paramref name="font"/>,
  /// application-modal. Returns the chosen font, or <see langword="null"/> when cancelled.
  /// </summary>
  Font? ShowFontDialog(Font font);

  /// <summary>
  /// Which of the checks in <paramref name="options"/> the dialog this backend would show for them
  /// performs itself (overwrite and create prompts, existence checks, extension adding …); the core
  /// runs the rest after the dialog answers. The default claims none.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  FileDialogFlags HandledFileDialogFlags(in FileDialogOptions options) => FileDialogFlags.None;
#else
  FileDialogFlags HandledFileDialogFlags(in FileDialogOptions options);
#endif

  /// <summary>
  /// Shows the platform's native color picker with the full option set of
  /// <see cref="ColorDialog"/>. Returns the chosen color, or <see langword="null"/> when cancelled.
  /// The default ignores every option but the color.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  Color? ShowColorDialog(in ColorDialogOptions options) => this.ShowColorDialog(options.Color);
#else
  Color? ShowColorDialog(in ColorDialogOptions options);
#endif

  /// <summary>
  /// Shows the platform's native font picker with the full option set of <see cref="FontDialog"/>.
  /// Returns the chosen font and text colour, or <see langword="null"/> when cancelled. The default
  /// ignores every option but the font and hands the colour back unchanged.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  FontDialogResult? ShowFontDialog(in FontDialogOptions options)
      => this.ShowFontDialog(options.Font) is { } font ? new FontDialogResult(font, options.Color) : null;
#else
  FontDialogResult? ShowFontDialog(in FontDialogOptions options);
#endif

  /// <summary>
  /// How many of the units <see cref="MeasureText"/> answers in one typographic point of a font
  /// covers: 96/72 times <see cref="GetDpiScale"/> where a unit is a 96-DPI pixel (Win32, GTK), 1 where
  /// it is the point itself (Cocoa). Printing turns measured text into paper lengths with it, so text
  /// measured on screen fits the page it is printed on.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  double TextUnitsPerPoint => this.GetDpiScale() * 96 / 72;
#else
  double TextUnitsPerPoint { get; }
#endif

  /// <summary>
  /// The platform's printing — printers, the print and page setup dialogs, print jobs — or
  /// <see langword="null"/> where it has none, which is the default, so a backend opts in by overriding.
  /// Created on first use; nothing about printing is loaded before.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IPrintSystem? Printing => null;
#else
  IPrintSystem? Printing { get; }
#endif

  /// <summary>
  /// Places plain text on the system clipboard, replacing its current content. The seam behind copy
  /// gestures (a grid's Ctrl+C); non-text formats are not part of the contract.
  /// </summary>
  void SetClipboardText(string text);

  /// <summary>
  /// Reads the plain-text content of the system clipboard, or <see langword="null"/> when it holds
  /// no text. The seam behind paste gestures (a grid's Ctrl+V); non-text formats are not part of
  /// the contract.
  /// </summary>
  string? GetClipboardText();

  /// <summary>
  /// Hands an absolute URI — a web address, a <c>file:</c> URI of a document, a <c>mailto:</c> link —
  /// to whatever the desktop opens it with (the browser, the help viewer, the mail client) and
  /// returns whether the platform accepted it. The seam behind <see cref="Help.ShowHelp(Control, string)"/>.
  /// The default declines, so a backend opts in by overriding rather than being broken by a new member.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool OpenUri(string uri) => false;
#else
  bool OpenUri(string uri);
#endif

  /// <summary>
  /// Puts the machine to sleep (<paramref name="hibernate"/> off) or into hibernation, the seam behind
  /// <see cref="Application.SetSuspendState"/>; <paramref name="force"/> and <paramref name="disableWakeEvent"/> are
  /// WinForms' (Win32 <c>SetSuspendState</c>), honoured where the platform has them. Answers whether the platform took
  /// the request; the default, <see langword="false"/>, is a platform that cannot.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool SetSuspendState(bool hibernate, bool force, bool disableWakeEvent) => false;
#else
  bool SetSuspendState(bool hibernate, bool force, bool disableWakeEvent);
#endif

  /// <summary>
  /// Queues <paramref name="action"/> for execution on the UI thread the message loop runs on and
  /// returns immediately. Safe to call from any thread; the loop executes queued work in posting
  /// order. The seam behind <see cref="Control.BeginInvoke"/> and the toolkit's
  /// <see cref="System.Threading.SynchronizationContext"/>.
  /// </summary>
  void Post(Action action);

  /// <summary>
  /// Enters the platform message loop and blocks until <see cref="Quit"/> is called; the core calls it when the
  /// running <see cref="ApplicationContext"/> ends. <paramref name="mainWindow"/> is the main form's window, already
  /// shown, or null for a loop without a form. Must be invoked on the thread that created the widgets.
  /// </summary>
  void Run(IWindowPeer? mainWindow);

  /// <summary>Requests that the running message loop exit.</summary>
  void Quit();

  /// <summary>
  /// Processes the messages waiting in the loop's queue and returns without waiting for more: the seam behind
  /// <see cref="Application.DoEvents"/>. The default does nothing.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DoEvents() { }
#else
  void DoEvents();
#endif

  /// <summary>
  /// Whether the backend synthesizes window messages from its events for <c>Control.WndProc</c> (GTK, Cocoa), and so
  /// needs the realized controls found by handle. Win32 hands its real messages over itself. The default is no.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool SynthesizesWindowMessages => false;
#else
  bool SynthesizesWindowMessages { get; }
#endif

  /// <summary>
  /// Asks the loop to call <paramref name="handler"/> each time it has processed what was waiting and is about
  /// to wait, or stops that for <see langword="null"/>: the seam behind <see cref="Application.Idle"/>. Returns
  /// whether the backend does it; the default declines, and the core raises the event from a timer instead.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool SetIdleHandler(Action? handler) => false;
#else
  bool SetIdleHandler(Action? handler);
#endif

  /// <summary>
  /// Shows the native message box like <see cref="ShowMessageBox(string, string, MessageBoxButtons, MessageBoxIcon, IWindowPeer)"/>,
  /// with the button that starts focused and the <see cref="MessageBoxOptions"/> the platform knows. The default
  /// forwards without them.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon,
      MessageBoxDefaultButton defaultButton, MessageBoxOptions options, IWindowPeer? owner)
      => this.ShowMessageBox(text, caption, buttons, icon, owner);
#else
  DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon,
      MessageBoxDefaultButton defaultButton, MessageBoxOptions options, IWindowPeer? owner);
#endif

  /// <summary>
  /// The monitors of the desktop — the seam behind <see cref="Screen"/> — or <see langword="null"/> when the
  /// platform cannot enumerate them (the default): the core then reports one screen of <see cref="GetScreenSize"/>.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IReadOnlyList<ScreenInfo>? GetScreens() => null;
#else
  IReadOnlyList<ScreenInfo>? GetScreens();
#endif

  /// <summary>
  /// One desktop metric or setting — the seam behind <see cref="SystemInformation"/> — or <see langword="null"/>
  /// when the platform has none (the default): the core then answers with the Windows default at 96 DPI.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int? GetSystemMetric(SystemMetric metric) => null;
#else
  int? GetSystemMetric(SystemMetric metric);
#endif

  /// <summary>
  /// A length metric at <paramref name="dpi"/> (the <c>SystemInformation.Get…ForDpi</c> methods), or <see langword="null"/>
  /// (the default): the core then scales the value at the display's DPI.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int? GetSystemMetricForDpi(SystemMetric metric, int dpi) => null;
#else
  int? GetSystemMetricForDpi(SystemMetric metric, int dpi);
#endif

  /// <summary>
  /// The keyboard input language in use (<paramref name="systemDefault"/> <see langword="false"/>) or the system's
  /// default one — the seam behind <see cref="InputLanguage.CurrentInputLanguage"/> and
  /// <see cref="InputLanguage.DefaultInputLanguage"/>. The default, <see langword="null"/>, falls back to the culture.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  InputLanguage? GetInputLanguage(bool systemDefault) => null;
#else
  InputLanguage? GetInputLanguage(bool systemDefault);
#endif

  /// <summary>The installed keyboard input languages, or <see langword="null"/> when the platform cannot list them (the default).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IReadOnlyList<InputLanguage>? GetInputLanguages() => null;
#else
  IReadOnlyList<InputLanguage>? GetInputLanguages();
#endif

  /// <summary>Switches the keyboard input language; the default, a platform that cannot, ignores it.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetInputLanguage(InputLanguage language) { }
#else
  void SetInputLanguage(InputLanguage language);
#endif

  /// <summary>
  /// The modifier keys held down right now, outside any key event — the seam behind <see cref="Control.ModifierKeys"/>.
  /// The default reports none.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  Keys GetModifierKeys() => Keys.None;
#else
  Keys GetModifierKeys();
#endif

  /// <summary>
  /// Whether the toggle key <paramref name="key"/> (<see cref="Keys.CapsLock"/>, <see cref="Keys.NumLock"/>,
  /// <see cref="Keys.Scroll"/> or <see cref="Keys.Insert"/>) is switched on right now — the seam behind
  /// <see cref="Control.IsKeyLocked"/>. The default reports none on.
  /// </summary>
  /// <param name="key">One of the four toggle keys; the caller checks it.</param>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool IsKeyLocked(Keys key) => false;
#else
  bool IsKeyLocked(Keys key);
#endif

  /// <summary>
  /// The mouse buttons held down right now, outside any mouse event — the seam behind <see cref="Control.MouseButtons"/>.
  /// The default reports none.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  MouseButtons GetMouseButtons() => MouseButtons.None;
#else
  MouseButtons GetMouseButtons();
#endif

  /// <summary>Empties the system clipboard. The default replaces its content with nothing it can (no-op).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void ClearClipboard() { }
#else
  void ClearClipboard();
#endif

  /// <summary>
  /// Places an image this backend created on the clipboard, replacing its content. Returns whether it did; the
  /// default declines.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool SetClipboardImage(IImage image) => false;
#else
  bool SetClipboardImage(IImage image);
#endif

  /// <summary>The image on the clipboard, as an image of this backend, or <see langword="null"/> (the default).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IImage? GetClipboardImage() => null;
#else
  IImage? GetClipboardImage();
#endif

  /// <summary>
  /// The platform's number for the clipboard format named <paramref name="format"/>, registering it (Win32's
  /// <c>RegisterClipboardFormat</c>), behind <see cref="DataFormats.GetFormat(string)"/>; 0 (the default) where the
  /// platform does not number formats, and the toolkit numbers it itself.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int RegisterClipboardFormat(string format) => 0;
#else
  int RegisterClipboardFormat(string format);
#endif

  /// <summary>The platform's name of the clipboard format numbered <paramref name="id"/>, or <see langword="null"/> (the default).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  string? GetClipboardFormatName(int id) => null;
#else
  string? GetClipboardFormatName(int id);
#endif

  /// <summary>
  /// Replaces the clipboard's content with every part of <paramref name="content"/> at once (#764). Returns
  /// <see langword="true"/> when placed, <see langword="false"/> when the clipboard was busy (another application holds
  /// it; the caller retries), and <see langword="null"/> (the default) where the backend places only text and images.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool? SetClipboardContent(ClipboardContent content) => null;
#else
  bool? SetClipboardContent(ClipboardContent content);
#endif

  /// <summary>The bytes the clipboard holds under the <see cref="DataFormats"/> name <paramref name="format"/>, or <see langword="null"/> (the default).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  byte[]? GetClipboardFormat(string format) => null;
#else
  byte[]? GetClipboardFormat(string format);
#endif

  /// <summary>The file list on the clipboard, or <see langword="null"/> (the default).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  string[]? GetClipboardFiles() => null;
#else
  string[]? GetClipboardFiles();
#endif

  /// <summary>
  /// Synthesizes key strokes as if the user typed them, into whichever window has the keyboard focus — the seam
  /// behind <see cref="SendKeys"/>. Returns whether the platform did; the default declines, and the core delivers
  /// the keys to the focused control of the active form itself.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool SendKeys(ReadOnlySpan<KeyStroke> strokes) => false;
#else
  bool SendKeys(ReadOnlySpan<KeyStroke> strokes);
#endif
}
