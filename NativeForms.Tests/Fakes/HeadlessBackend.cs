using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Tests.Fakes;

/// <summary>
/// A display-free backend that records every peer interaction, so control-tree, realization, paint
/// and input logic can be unit-tested without a windowing system. <see cref="Run"/> returns
/// immediately rather than blocking on a message loop.
/// </summary>
internal sealed partial class HeadlessBackend : IPlatformBackend {
  public List<HeadlessPeer> Created { get; } = [];
  public List<HeadlessTimerPeer> Timers { get; } = [];
  public List<HeadlessNotifyIconPeer> NotifyIcons { get; } = [];
  public bool DidRun { get; private set; }
  public bool DidQuit { get; private set; }

  /// <summary>Optional callback invoked inside <see cref="Run"/>, standing in for the work a real
  /// message loop would dispatch while it pumps (timer arming, event handlers, …).</summary>
  public Action? RunAction { get; set; }

  /// <summary>Optional callback invoked inside <see cref="HeadlessWindowPeer.RunModal"/>, standing in
  /// for the nested modal loop — tests use it to click buttons or close the dialog.</summary>
  public Action<HeadlessWindowPeer>? ModalAction { get; set; }

  /// <summary>Every <see cref="ShowMessageBox(string, string, MessageBoxButtons, MessageBoxIcon, IWindowPeer?)"/> call, in the order it arrived — including the
  /// owner window peer (or <see langword="null"/> for the ownerless overloads).</summary>
  public List<(string Text, string Caption, MessageBoxButtons Buttons, MessageBoxIcon Icon, IWindowPeer? Owner)> MessageBoxes { get; } = [];

  /// <summary>The scripted verdict <see cref="ShowMessageBox(string, string, MessageBoxButtons, MessageBoxIcon, IWindowPeer?)"/> returns.</summary>
  public DialogResult MessageBoxResult { get; set; } = DialogResult.OK;

  /// <summary>The options of the most recent <see cref="ShowFileDialog"/> call.</summary>
  public FileDialogOptions? LastFileDialog { get; private set; }

  /// <summary>The scripted paths <see cref="ShowFileDialog"/> returns (null = user cancelled).</summary>
  public string[]? FileDialogResult { get; set; }

  /// <summary>The initial color of the most recent <see cref="ShowColorDialog(Color)"/> call.</summary>
  public Color? LastColorDialogColor { get; private set; }

  /// <summary>The scripted color <see cref="ShowColorDialog(Color)"/> returns (null = user cancelled).</summary>
  public Color? ColorDialogResult { get; set; }

  /// <summary>The initial font of the most recent <see cref="ShowFontDialog(Font)"/> call.</summary>
  public Font? LastFontDialogFont { get; private set; }

  /// <summary>The scripted font <see cref="ShowFontDialog(Font)"/> returns (null = user cancelled).</summary>
  public Font? FontDialogResult { get; set; }

  /// <summary>Verdicts <see cref="ShowMessageBox(string, string, MessageBoxButtons, MessageBoxIcon, IWindowPeer?)"/> answers in turn before falling back to <see cref="MessageBoxResult"/>.</summary>
  public Queue<DialogResult> MessageBoxResults { get; } = new();

  /// <summary>
  /// What the user confirms in turn, one entry per OK press, taking over from
  /// <see cref="FileDialogResult"/> while it holds anything; a null entry is a cancel.
  /// </summary>
  public Queue<string[]?> FileDialogScript { get; } = new();

  /// <summary>Every <see cref="ShowFileDialog"/> call's options, in order — one per time the dialog opened.</summary>
  public List<FileDialogOptions> FileDialogs { get; } = [];

  /// <summary>
  /// Whether the fake keeps its dialog open the way GTK, Cocoa and the Win32 file dialogs do: each
  /// confirmed entry goes through <see cref="FileDialogOptions.Validate"/>, and a refused one moves on to
  /// the next entry of <see cref="FileDialogScript"/> without the dialog closing.
  /// </summary>
  public bool ValidatesFileDialog { get; set; }

  /// <summary>
  /// The checks the fake claims to perform itself (<see cref="HandledFileDialogFlags"/>): all of them
  /// by default, so a scripted path is taken as it is; tests of the core's own checks clear it.
  /// </summary>
  public FileDialogFlags HandledFlags { get; set; } = AllChecks;

  /// <summary>Every check a backend can claim.</summary>
  public const FileDialogFlags AllChecks = FileDialogFlags.CheckFileExists | FileDialogFlags.CheckPathExists
      | FileDialogFlags.OverwritePrompt | FileDialogFlags.CreatePrompt | FileDialogFlags.AddExtension
      | FileDialogFlags.ValidateNames | FileDialogFlags.DereferenceLinks | FileDialogFlags.CheckWriteAccess
      | FileDialogFlags.SelectReadOnly;

  /// <summary>The state the fake's "open as read-only" box is in when the user confirms.</summary>
  public bool FileDialogReadOnlyChecked { get; set; }

  /// <summary>Whether the user presses the Help button (when there is one) each time a dialog opens.</summary>
  public bool PressesHelp { get; set; }

  /// <summary>The custom colours the most recent colour dialog opened with.</summary>
  public int[]? SeededCustomColors { get; private set; }

  /// <summary>The custom colours the user leaves in the colour dialog, written into its slots; null leaves them.</summary>
  public int[]? CustomColorsAnswer { get; set; }

  /// <summary>The options of the most recent <see cref="ShowColorDialog(in ColorDialogOptions)"/> call.</summary>
  public ColorDialogOptions? LastColorDialog { get; private set; }

  /// <summary>The options of the most recent <see cref="ShowFontDialog(in FontDialogOptions)"/> call.</summary>
  public FontDialogOptions? LastFontDialog { get; private set; }

  /// <summary>The colour the scripted font dialog answers with.</summary>
  public Color FontDialogColor { get; set; } = Color.Black;

  /// <summary>Choices the user applies, in order, before confirming the font dialog.</summary>
  public List<FontDialogResult> FontDialogApplies { get; } = [];

  /// <summary>Every <see cref="SetClipboardText"/> call, in the order it arrived.</summary>
  public List<string> ClipboardTexts { get; } = [];

  /// <summary>The scripted text <see cref="GetClipboardText"/> returns (null = no text on the clipboard).</summary>
  public string? ClipboardText { get; set; }

  /// <summary>Every <see cref="SetSuspendState"/> request: hibernate, force, disable wake events.</summary>
  public List<(bool Hibernate, bool Force, bool DisableWakeEvent)> SuspendRequests { get; } = [];

  /// <summary>What <see cref="SetSuspendState"/> answers.</summary>
  public bool SuspendResult { get; set; }

  /// <inheritdoc/>
  public bool SetSuspendState(bool hibernate, bool force, bool disableWakeEvent) {
    this.SuspendRequests.Add((hibernate, force, disableWakeEvent));
    return this.SuspendResult;
  }

  /// <summary>Every <see cref="OpenUri"/> call, in the order it arrived.</summary>
  public List<string> OpenedUris { get; } = [];

  /// <summary>The scripted verdict <see cref="OpenUri"/> returns.</summary>
  public bool OpenUriResult { get; set; } = true;

  /// <inheritdoc/>
  public bool OpenUri(string uri) {
    this.OpenedUris.Add(uri);
    return this.OpenUriResult;
  }

  /// <summary>Every action handed to <see cref="Post"/>, recorded before it executes.</summary>
  public List<Action> PostedActions { get; } = [];

  public string Name => "Headless";
  public bool IsSupported => true;

  /// <summary>The theme served to controls; swappable so tests can script a desktop theme change
  /// (swap, then <see cref="FireThemeChanged"/>).</summary>
  public ITheme Theme { get; set; } = DefaultTheme.Instance;

  /// <inheritdoc/>
  public event EventHandler? ThemeChanged;

  public bool? DarkAppearance { get; private set; }
  /// <summary>Whether the native widgets answer a theme by wearing it, as GTK's do; off by default, as elsewhere.</summary>
  [ThreadStatic] public static bool WidgetsWearThemes;

  public void SetApplicationAppearance(bool? dark) => this.DarkAppearance = dark;

  /// <summary>Raises <see cref="ThemeChanged"/> as the platform would after a desktop theme change.</summary>
  public void FireThemeChanged() => this.ThemeChanged?.Invoke(this, EventArgs.Empty);

  /// <summary>The fake DPI scale <see cref="GetDpiScale"/> reports; settable so tests can assert
  /// logical-to-device math against a known factor.</summary>
  public double DpiScale { get; set; } = 1.0;

  public double GetDpiScale() => this.DpiScale;

  /// <summary>The fake printing; <see langword="null"/> plays a platform without printing.</summary>
  public HeadlessPrintSystem? PrintSystem { get; set; }

  public IPrintSystem? Printing => this.PrintSystem;

  /// <summary>The peer holding the simulated keyboard focus, or null while nothing is focused.</summary>
  public HeadlessPeer? FocusedPeer { get; private set; }

  /// <summary>Moves the simulated focus like a real windowing system: the previous peer raises
  /// LostFocus first, then the new one raises GotFocus.</summary>
  internal void SetSimulatedFocus(HeadlessPeer peer) {
    if (ReferenceEquals(this.FocusedPeer, peer))
      return;

    var previous = this.FocusedPeer;
    this.FocusedPeer = peer;
    previous?.RaiseLostFocus();
    peer.RaiseGotFocus();
  }

  /// <summary>The fake screen size <see cref="GetScreenSize"/> reports; settable so tests can
  /// assert the core's centering math against a known geometry.</summary>
  public Size ScreenSize { get; set; } = new(1920, 1080);

  public Size GetScreenSize() => this.ScreenSize;

  /// <summary>How many times the core asked for the alert sound.</summary>
  public int BeepCount { get; private set; }

  public void Beep() => ++this.BeepCount;

  public DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, IWindowPeer? owner = null) {
    this.MessageBoxes.Add((text, caption, buttons, icon, owner));
    return this.MessageBoxResults.Count > 0 ? this.MessageBoxResults.Dequeue() : this.MessageBoxResult;
  }

  /// <summary>What <see cref="CreateTaskDialog"/> hands out; <see langword="null"/> composes the dialog from controls.</summary>
  public Func<ITaskDialogPeer?>? TaskDialogFactory { get; set; }

  public ITaskDialogPeer? CreateTaskDialog() => this.TaskDialogFactory?.Invoke();

  public string[]? ShowFileDialog(in FileDialogOptions options) {
    this.LastFileDialog = options;
    this.FileDialogs.Add(options);
    if (this.PressesHelp)
      options.HelpRequested?.Invoke();

    if (this.FileDialogs.Count > 100)
      throw new InvalidOperationException("The file dialog keeps reopening: a check refuses every scripted answer.");

    if (this.FileDialogScript.Count == 0)
      return this.FileDialogResult is { } single ? this.Confirm(options, single) : null;

    while (this.FileDialogScript.Count > 0) {
      if (this.FileDialogScript.Dequeue() is not { } chosen)
        return null;

      if (!this.ValidatesFileDialog || options.Validate is null)
        return this.Confirm(options, chosen);

      if (options.Validate(chosen) is { } accepted)
        return this.Confirm(options, accepted);
    }

    return null;
  }

  private string[] Confirm(in FileDialogOptions options, string[] paths) {
    options.ReadOnlyCheckedChanged?.Invoke(this.FileDialogReadOnlyChecked);
    return paths;
  }

  public FileDialogFlags HandledFileDialogFlags(in FileDialogOptions options) => this.HandledFlags;

  public Color? ShowColorDialog(Color color) {
    this.LastColorDialogColor = color;
    return this.ColorDialogResult;
  }

  public Color? ShowColorDialog(in ColorDialogOptions options) {
    this.LastColorDialog = options;
    this.SeededCustomColors = options.CustomColors is { } seed ? (int[])seed.Clone() : null;
    if (options.CustomColors is { } custom && this.CustomColorsAnswer is { } answer)
      answer.AsSpan(0, Math.Min(answer.Length, custom.Length)).CopyTo(custom);
    if (this.PressesHelp)
      options.HelpRequested?.Invoke();

    return this.ShowColorDialog(options.Color);
  }

  public Font? ShowFontDialog(Font font) {
    this.LastFontDialogFont = font;
    return this.FontDialogResult;
  }

  public FontDialogResult? ShowFontDialog(in FontDialogOptions options) {
    this.LastFontDialog = options;
    if (this.PressesHelp)
      options.HelpRequested?.Invoke();

    foreach (var applied in this.FontDialogApplies)
      options.Apply?.Invoke(applied);

    return this.ShowFontDialog(options.Font) is { } font ? new FontDialogResult(font, this.FontDialogColor) : null;
  }

  /// <summary>
  /// Whether this backend accepts the check-box promotion (PRD §12). Off by default, so every test that
  /// does not ask for it keeps exercising the owner-drawn path — which is what the paint-level
  /// assertions throughout the suite depend on.
  /// </summary>
  public bool OfferNativeCheckBox { get; set; }

  /// <summary>Whether this backend accepts the slider promotion (PRD §12). Off by default.</summary>
  public bool OfferNativeTrackBar { get; set; }

  /// <summary>The last slider peer handed out, so a test can drive it like the real widget.</summary>
  public HeadlessTrackBarPeer? LastTrackBar { get; private set; }

  public ITrackBarPeer? CreateTrackBar(bool vertical)
      => !this.OfferNativeTrackBar ? null : this.LastTrackBar = this.Track(new HeadlessTrackBarPeer { Vertical = vertical });

  /// <summary>Whether this backend accepts the caption-frame promotion (PRD §12). Off by default.</summary>
  public bool OfferNativeGroupBox { get; set; }

  /// <summary>The last frame peer handed out, so a test can inspect what it was given.</summary>
  public HeadlessGroupBoxPeer? LastGroupBox { get; private set; }

  public IGroupBoxPeer? CreateGroupBox()
      => !this.OfferNativeGroupBox ? null : this.LastGroupBox = this.Track(new HeadlessGroupBoxPeer());

  /// <summary>Whether this backend accepts the list promotion (PRD §12). Off by default.</summary>
  public bool OfferNativeListBox { get; set; }

  /// <summary>The last list peer handed out, so a test can drive it like the real widget.</summary>
  public HeadlessListBoxPeer? LastListBox { get; private set; }

  public IListBoxPeer? CreateListBox()
      => !this.OfferNativeListBox ? null : this.LastListBox = this.Track(new HeadlessListBoxPeer());

  /// <summary>Whether this backend accepts the drop-down-list promotion (PRD §12). Off by default.</summary>
  public bool OfferNativeComboBox { get; set; }

  /// <summary>The last combo peer handed out, so a test can drive it like the real widget.</summary>
  public HeadlessComboBoxPeer? LastComboBox { get; private set; }

  public IComboBoxPeer? CreateComboBox()
      => !this.OfferNativeComboBox ? null : this.LastComboBox = this.Track(new HeadlessComboBoxPeer());

  /// <summary>Whether this backend accepts the scroll-bar promotion (PRD §12). Off by default.</summary>
  public bool OfferNativeScrollBar { get; set; }

  /// <summary>The last scroll-bar peer handed out, so a test can drive it like the real widget.</summary>
  public HeadlessScrollBarPeer? LastScrollBar { get; private set; }

  public IScrollBarPeer? CreateScrollBar(bool vertical)
      => !this.OfferNativeScrollBar ? null : this.LastScrollBar = this.Track(new HeadlessScrollBarPeer { Vertical = vertical });

  /// <summary>Whether this backend accepts the hyperlink promotion (PRD §12). Off by default.</summary>
  public bool OfferNativeLinkLabel { get; set; }

  /// <summary>The last hyperlink peer handed out, so a test can drive it like the real widget.</summary>
  public HeadlessLinkLabelPeer? LastLinkLabel { get; private set; }

  public ILinkLabelPeer? CreateLinkLabel()
      => !this.OfferNativeLinkLabel ? null : this.LastLinkLabel = this.Track(new HeadlessLinkLabelPeer());

  /// <summary>Whether this backend accepts the progress-bar promotion (PRD §12). Off by default.</summary>
  public bool OfferNativeProgressBar { get; set; }

  /// <summary>The last progress peer handed out, so a test can inspect what the widget was told.</summary>
  public HeadlessProgressBarPeer? LastProgressBar { get; private set; }

  public IProgressBarPeer? CreateProgressBar()
      => !this.OfferNativeProgressBar ? null : this.LastProgressBar = this.Track(new HeadlessProgressBarPeer());

  /// <summary>Whether this backend has a (fake) browser engine. Off by default, like a backend without one.</summary>
  public bool OfferWebView { get; set; }

  /// <summary>The last browser peer handed out, so a test can drive it like the real engine.</summary>
  public HeadlessWebViewPeer? LastWebView { get; private set; }

  public bool IsWebViewAvailable => this.OfferWebView;

  /// <summary>What <see cref="WebViewVersion"/> answers.</summary>
  public string? EngineVersion { get; set; }

  public string? WebViewVersion => this.EngineVersion;

  public IWebViewPeer? CreateWebView()
      => !this.OfferWebView ? null : this.LastWebView = this.Track(new HeadlessWebViewPeer());

  /// <summary>The last check-box peer handed out, so a test can drive it like the real widget.</summary>
  public HeadlessCheckBoxPeer? LastCheckBox { get; private set; }

  public ICheckBoxPeer? CreateCheckBox()
      => !this.OfferNativeCheckBox ? null : this.LastCheckBox = this.Track(new HeadlessCheckBoxPeer());

  /// <summary>Whether this backend accepts the radio-button promotion (PRD §12). Off by default.</summary>
  public bool OfferNativeRadioButton { get; set; }

  /// <summary>Every radio peer handed out, in realization order, so a test can drive a whole group.</summary>
  public List<HeadlessRadioButtonPeer> RadioButtons { get; } = [];

  public IRadioButtonPeer? CreateRadioButton() {
    if (!this.OfferNativeRadioButton)
      return null;

    var peer = this.Track(new HeadlessRadioButtonPeer());
    this.RadioButtons.Add(peer);
    return peer;
  }

  public IWindowPeer CreateWindow() => this.Track(new HeadlessWindowPeer(this));
  /// <summary>
  /// Whether this fake claims a button widget that renders an image beside a caption. Off by
  /// default, which models the classic Win32 button — the backend that cannot, and therefore the
  /// one whose painted fallback needs testing.
  /// </summary>
  public bool OfferButtonImageWithText { get; set; }

  public bool ButtonRendersImageWithText => this.OfferButtonImageWithText;

  public IButtonPeer CreateButton() => this.Track(new HeadlessButtonPeer());
  public ILabelPeer CreateLabel() => this.Track(new HeadlessLabelPeer());
  public ITextBoxPeer CreateTextBox() => this.Track(new HeadlessTextBoxPeer());
  public IRichTextBoxPeer CreateRichTextBox() => this.Track(new HeadlessRichTextBoxPeer());
  /// <summary>
  /// Whether canvases this fake creates can also drag virtual files natively
  /// (<see cref="HeadlessVirtualFileCanvasPeer"/>). Off by default, which models a backend that can
  /// only drag existing paths — the one the core's temporary-folder fallback serves.
  /// </summary>
  public bool OfferVirtualFileDrag { get; set; }

  public ICanvasPeer CreateCanvas() => this.Track(this.OfferVirtualFileDrag ? new HeadlessVirtualFileCanvasPeer() : new HeadlessCanvasPeer());
  public IPopupPeer CreatePopup(IWindowPeer? owner) => this.Track(new HeadlessPopupPeer { OwnerWindow = owner });
  /// <summary>What <see cref="GetSystemIcon"/> answers; <see langword="null"/> (the default) leaves it to the glyph.</summary>
  public Func<SystemIcon, int, IImage?>? SystemIconFactory { get; set; }

  /// <summary>Every <see cref="GetSystemIcon"/> call, in order.</summary>
  public List<(SystemIcon Icon, int Size)> SystemIconRequests { get; } = [];

  public IImage? GetSystemIcon(SystemIcon icon, int size) {
    this.SystemIconRequests.Add((icon, size));
    return this.SystemIconFactory?.Invoke(icon, size);
  }

  /// <summary>Every <see cref="GetFileIcon"/> call, in order.</summary>
  public List<(string Path, int Size)> FileIconRequests { get; } = [];

  public IImage? GetFileIcon(string path, int size) {
    this.FileIconRequests.Add((path, size));
    return this.CreateImage(size, size, new int[size * size]);
  }

  public IImage CreateImage(int width, int height, ReadOnlySpan<int> argb)
      => this.ImageFactory is { } factory ? factory(width, height, argb.ToArray()) : new HeadlessImage(width, height, argb.ToArray());

  /// <summary>Makes the images <see cref="CreateImage"/> hands out instead of <see cref="HeadlessImage"/>s —
  /// a real backend's, so a control realized here can be painted onto that backend's surface.</summary>
  public Func<int, int, int[], IImage>? ImageFactory { get; set; }

  public IBitmapSurface CreateBitmapSurface(int width, int height, Color background)
      => this.SurfaceFactory is { } factory ? factory(width, height, background) : this.LastBitmapSurface = new HeadlessBitmapSurface(width, height, background);

  /// <summary>Makes the surfaces <see cref="CreateBitmapSurface"/> hands out instead of <see cref="HeadlessBitmapSurface"/>s —
  /// a real backend's, so what is drawn on them can be read back.</summary>
  public Func<int, int, Color, IBitmapSurface>? SurfaceFactory { get; set; }

  /// <summary>The bitmap surface <see cref="CreateBitmapSurface"/> made last, so a test can see whether it was released.</summary>
  public HeadlessBitmapSurface? LastBitmapSurface { get; private set; }

  /// <summary>The colour the fake eyedropper samples; <see cref="Color.Empty"/> models an unsupported screen.</summary>
  public Color ScreenPixel { get; set; } = Color.Empty;

  public Color SampleScreenPixel(Point screen) => this.ScreenPixel;

  /// <summary>What <see cref="GetCursorPosition"/> reports; <see langword="null"/> plays a backend that cannot.</summary>
  public Point? CursorPosition { get; set; } = Point.Empty;

  public Point? GetCursorPosition() => this.CursorPosition;

  /// <summary>Moves the fake pointer: what <see cref="GetCursorPosition"/> reports next.</summary>
  public bool SetCursorPosition(Point screen) {
    this.CursorPosition = screen;
    return true;
  }

  /// <summary>The rectangle <see cref="SetCursorClip"/> confines the fake pointer to, or <see langword="null"/>.</summary>
  public Rectangle? CursorClip { get; set; }

  public bool SetCursorClip(Rectangle? screen) {
    this.CursorClip = screen;
    return true;
  }

  public Rectangle? GetCursorClip() => this.CursorClip;

  /// <summary>What <see cref="ClientAreaAnimation"/> reports; <see langword="null"/> plays a backend that cannot tell.
  /// Off by default, so no test starts the shared frame clock (and leaves its timer to the next test)
  /// unless it asks for animation.</summary>
  public bool? ClientAreaAnimation { get; set; } = false;

  /// <summary>What <see cref="IPlatformBackend.IsRemoteSession"/> reports; <see langword="null"/> plays a backend that cannot tell.</summary>
  public bool? IsRemoteSession { get; set; }

  /// <summary>Every <see cref="IPlatformBackend.SetLiteRendering"/> call, in order.</summary>
  public List<bool> LiteRenderingCalls { get; } = [];

  public void SetLiteRendering(bool lite) => this.LiteRenderingCalls.Add(lite);
  /// <summary>Whether <see cref="MeasureText"/> scales its 96-dpi answer by <see cref="DpiScale"/>, as a
  /// real backend's text grows with the DPI (the <see cref="IPlatformBackend.MeasureText"/> contract).
  /// Off by default, so tests that only scale geometry keep the plain 7 px/16 px measure.</summary>
  public bool ScalesText { get; set; }

  /// <summary>7 px per character and a 16 px line, scaled by <see cref="DpiScale"/> when
  /// <see cref="ScalesText"/> is set.</summary>
  /// <summary>When set, <see cref="MeasureText"/> scales its answer by the font's size over this size in
  /// points, as a real backend's text grows with the font — for zoom tests. Unset by default.</summary>
  public float? FontScaleBase { get; set; }

  /// <summary>When set, answers <see cref="MeasureText"/> in place of the 7 px/16 px measure — to play a
  /// real font's extents, e.g. Segoe UI's 347 px wide alphabet.</summary>
  public Func<string, Font, Size>? TextMeasure { get; set; }

  /// <summary>
  /// Plays a platform that draws on a window outside its paint (Win32): the surface
  /// <see cref="CreateWindowGraphics"/> hands out. <see langword="null"/> (the default) plays GTK 3 and Cocoa, which cannot.
  /// </summary>
  public Func<IControlPeer, IGraphics?>? WindowGraphics { get; set; }

  /// <inheritdoc/>
  public IGraphics? CreateWindowGraphics(IControlPeer peer) => this.WindowGraphics?.Invoke(peer);

  /// <summary>When set, answers <see cref="IPlatformBackend.MeasureLabelText"/>; unset it is
  /// <see cref="MeasureText"/>, the interface's default.</summary>
  public Func<string, Font, Size>? LabelTextMeasure { get; set; }

  /// <summary>When set, plays a platform that hands out the tables of its fonts' files; none by default.</summary>
  public Func<Font, string, byte[]?>? FontTables { get; set; }

  public byte[]? GetFontTable(Font font, string tag) => this.FontTables?.Invoke(font, tag);

  /// <summary>The families the platform plays to have installed; none by default.</summary>
  public string[] FontFamilies { get; set; } = [];

  public IReadOnlyList<string> GetFontFamilies() => this.FontFamilies;

  /// <summary>The fonts the application brought along, with where their files lie.</summary>
  public List<(byte[] File, string? Path)> AddedFonts { get; } = [];

  public bool AddFont(byte[] file, string? path) {
    this.AddedFonts.Add((file, path));
    return true;
  }

  public Size MeasureLabelText(string text, Font font)
      => this.LabelTextMeasure is { } measure ? measure(text, font) : this.MeasureText(text, font);

  public Size MeasureText(string text, Font font) {
    if (this.TextMeasure is { } measure)
      return measure(text, font);

    var size = RecordingGraphics.Measure(text);
    if (this.FontScaleBase is { } fontBase && fontBase > 0) {
      var factor = font.SizeInPoints / fontBase;
      size = new((int)Math.Round(size.Width * factor), (int)Math.Round(size.Height * factor));
    }
    return this.ScalesText
        ? new((int)Math.Round(size.Width * this.DpiScale), (int)Math.Round(size.Height * this.DpiScale))
        : size;
  }

  public ITimerPeer CreateTimer() {
    var peer = new HeadlessTimerPeer();
    this.Timers.Add(peer);
    return peer;
  }

  public INotifyIconPeer CreateNotifyIcon() {
    var peer = new HeadlessNotifyIconPeer();
    this.NotifyIcons.Add(peer);
    return peer;
  }

  public void Run(IWindowPeer? mainWindow) {
    this.DidRun = true;
    this.RunAction?.Invoke();
  }

  public void SetClipboardText(string text) => this.ClipboardTexts.Add(text);

  public string? GetClipboardText() => this.ClipboardText;

  /// <summary>Records the action, then executes it inline — there is no real loop to defer to, so
  /// the "queue" drains immediately and marshalling logic stays observable and deterministic.</summary>
  /// <summary>When set, <see cref="Post"/> only queues here and the test drains it, as a loop another thread posts to does.</summary>
  public System.Collections.Concurrent.ConcurrentQueue<Action>? PostQueue { get; init; }

  public void Post(Action action) {
    if (this.PostQueue is { } queue) {
      queue.Enqueue(action);
      return;
    }

    this.PostedActions.Add(action);
    action();
  }

  public void Quit() => this.DidQuit = true;

  // --- The runtime API seams (#471) --------------------------------------------------------------

  /// <summary>How many times <see cref="DoEvents"/> pumped.</summary>
  public int DoEventsCount { get; private set; }

  /// <summary>Runs while <see cref="DoEvents"/> pumps, as waiting messages would.</summary>
  public Action? DoEventsAction { get; set; }

  /// <summary>Whether realized controls are found by handle for synthesized window messages, as on GTK and Cocoa.</summary>
  public bool SynthesizesWindowMessages { get; set; }

  public void DoEvents() {
    ++this.DoEventsCount;
    this.DoEventsAction?.Invoke();
  }

  /// <summary>Whether the fake raises <see cref="Application.Idle"/> itself; off plays a backend that leaves it to the core's timer.</summary>
  public bool RaisesIdle { get; set; } = true;

  /// <summary>The idle handler the core handed over, if any; a test calls it as the loop would.</summary>
  public Action? IdleHandler { get; private set; }

  public bool SetIdleHandler(Action? handler) {
    if (!this.RaisesIdle)
      return false;
    this.IdleHandler = handler;
    return true;
  }

  /// <summary>Every message box with a default button or options, in order.</summary>
  public List<(string Text, MessageBoxButtons Buttons, MessageBoxDefaultButton DefaultButton, MessageBoxOptions Options)> ExtendedMessageBoxes { get; } = [];

  public DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon,
      MessageBoxDefaultButton defaultButton, MessageBoxOptions options, IWindowPeer? owner) {
    this.ExtendedMessageBoxes.Add((text, buttons, defaultButton, options));
    return this.ShowMessageBox(text, caption, buttons, icon, owner);
  }

  /// <summary>The monitors <see cref="GetScreens"/> reports; <see langword="null"/> plays a backend that cannot enumerate them.</summary>
  public IReadOnlyList<ScreenInfo>? Screens { get; set; }

  public IReadOnlyList<ScreenInfo>? GetScreens() => this.Screens;

  /// <summary>The metrics <see cref="GetSystemMetric"/> reports; a missing one plays a platform without it.</summary>
  public Dictionary<SystemMetric, int> Metrics { get; } = [];

  public int? GetSystemMetric(SystemMetric metric) => this.Metrics.TryGetValue(metric, out var value) ? value : null;

  /// <summary>What <see cref="GetInputLanguage"/> reports for the language in use; <see cref="SetInputLanguage"/> sets it.</summary>
  public InputLanguage? InputLanguage { get; set; }

  /// <summary>What <see cref="GetInputLanguage"/> reports for the system default.</summary>
  public InputLanguage? DefaultInputLanguage { get; set; }

  /// <summary>What <see cref="GetInputLanguages"/> reports.</summary>
  public List<InputLanguage> InputLanguages { get; } = [];

  public InputLanguage? GetInputLanguage(bool systemDefault) => systemDefault ? this.DefaultInputLanguage : this.InputLanguage;

  public IReadOnlyList<InputLanguage>? GetInputLanguages() => this.InputLanguages;

  public void SetInputLanguage(InputLanguage language) => this.InputLanguage = language;

  /// <summary>What <see cref="GetModifierKeys"/> reports.</summary>
  public Keys ModifierKeys { get; set; }

  public Keys GetModifierKeys() => this.ModifierKeys;

  /// <summary>The toggle keys <see cref="IsKeyLocked"/> reports on.</summary>
  public HashSet<Keys> LockedKeys { get; } = [];

  public bool IsKeyLocked(Keys key) => this.LockedKeys.Contains(key);

  /// <summary>What <see cref="GetMouseButtons"/> reports.</summary>
  public MouseButtons MouseButtons { get; set; }

  public MouseButtons GetMouseButtons() => this.MouseButtons;

  /// <summary>How many times the clipboard was cleared.</summary>
  public int ClipboardClears { get; private set; }

  public void ClearClipboard() {
    ++this.ClipboardClears;
    this.ClipboardText = null;
    this.ClipboardImage = null;
    this.ClipboardFiles = null;
    this.ClipboardFormats.Clear();
  }

  /// <summary>The image on the fake clipboard.</summary>
  public IImage? ClipboardImage { get; set; }

  public bool SetClipboardImage(IImage image) {
    this.ClipboardImage = image;
    return true;
  }

  public IImage? GetClipboardImage() => this.ClipboardImage;

  /// <summary>
  /// Whether the fake places whole <see cref="ClipboardContent"/>s (a platform clipboard); off (the default) leaves the
  /// core to place text and images only.
  /// </summary>
  public bool CarriesClipboardContent { get; set; }

  /// <summary>How many more <see cref="SetClipboardContent"/> calls find the clipboard busy.</summary>
  public int ClipboardBusyFor { get; set; }

  /// <summary>Every <see cref="SetClipboardContent"/> call that placed its content, in order.</summary>
  public List<ClipboardContent> ClipboardContents { get; } = [];

  /// <summary>The formats on the fake clipboard by name, as another application would have placed them.</summary>
  public Dictionary<string, byte[]> ClipboardFormats { get; } = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>The files on the fake clipboard.</summary>
  public string[]? ClipboardFiles { get; set; }

  public bool? SetClipboardContent(ClipboardContent content) {
    if (!this.CarriesClipboardContent)
      return null;
    if (this.ClipboardBusyFor > 0) {
      --this.ClipboardBusyFor;
      return false;
    }

    this.ClipboardContents.Add(content);
    this.ClipboardText = content.Text;
    this.ClipboardImage = content.Image;
    this.ClipboardFiles = content.Files;
    this.ClipboardFormats.Clear();
    foreach (var (format, bytes) in content.Formats)
      this.ClipboardFormats[format] = bytes;
    return true;
  }

  public byte[]? GetClipboardFormat(string format) => this.ClipboardFormats.GetValueOrDefault(format);

  public string[]? GetClipboardFiles() => this.ClipboardFiles;

  /// <summary>Whether the fake synthesizes keys itself; off (the default) leaves them to the core.</summary>
  public bool SynthesizesKeys { get; set; }

  /// <summary>Every key stroke the fake synthesized.</summary>
  public List<KeyStroke> SentKeys { get; } = [];

  public bool SendKeys(ReadOnlySpan<KeyStroke> strokes) {
    if (!this.SynthesizesKeys)
      return false;
    foreach (var stroke in strokes)
      this.SentKeys.Add(stroke);
    return true;
  }

  private T Track<T>(T peer) where T : HeadlessPeer {
    peer.Owner = this;
    this.Created.Add(peer);
    return peer;
  }
}

/// <summary>Base recorder peer.</summary>
internal abstract partial class HeadlessPeer : IControlPeer {
  private static long _lastHandle;

  /// <summary>A process-unique stand-in for a native handle, so identity can be asserted.</summary>
  public nint NativeHandle { get; } = (nint)Interlocked.Increment(ref _lastHandle);

  public Rectangle Bounds { get; private set; }
  public string Text { get; private set; } = string.Empty;

  /// <summary>The accessible name the core last published.</summary>
  public string? AccessibleName { get; private set; }

  /// <summary>The accessible description the core last published.</summary>
  public string? AccessibleDescription { get; private set; }

  /// <summary>The role the core last published.</summary>
  public AccessibleRole AccessibleRole { get; private set; }

  public void SetAccessibleInfo(string? name, string? description, AccessibleRole role) {
    this.AccessibleName = name;
    this.AccessibleDescription = description;
    this.AccessibleRole = role;
  }

  /// <summary>The control the core attached for accessibility queries.</summary>
  public Control? AccessibleOwner { get; private set; }

  /// <summary>Every accessibility notification the core raised, in order; null until the first.</summary>
  public List<(AccessibleEvent Kind, AccessibleObject Element)>? AccessibleEvents { get; private set; }

  public void AttachAccessible(Control owner) => this.AccessibleOwner = owner;

  /// <summary>Simulates a key pressed on the platform widget with the focus, as the backends offer it; returns whether the core consumed it.</summary>
  public bool RaiseWidgetKey(Keys key, KeyModifiers modifiers = KeyModifiers.None) => this.AccessibleOwner!.OfferWidgetKey(new(key, modifiers));

  /// <summary>Simulates the character of a key typed on the platform widget with the focus; returns whether the core consumed it.</summary>
  public bool RaiseWidgetCharacter(ref char character) => this.AccessibleOwner!.OfferWidgetCharacter(ref character);

  /// <summary>Simulates a key released on the platform widget with the focus; returns whether the core consumed it.</summary>
  public bool RaiseWidgetKeyUp(Keys key, KeyModifiers modifiers = KeyModifiers.None) => this.AccessibleOwner!.OfferWidgetKeyUp(new(key, modifiers));

  public void NotifyAccessible(AccessibleEvent kind, AccessibleObject element)
      => (this.AccessibleEvents ??= []).Add((kind, element));

  /// <summary>Every live-region announcement the core made, in order.</summary>
  public List<(string Text, AutomationLiveSetting Setting)> LiveRegions { get; } = [];

  public void NotifyLiveRegion(string text, AutomationLiveSetting setting) => this.LiveRegions.Add((text, setting));

  public bool Visible { get; private set; }
  public bool Enabled { get; private set; }
  public bool Disposed { get; private set; }

  /// <summary>The last font pushed by the core, or null while the platform default applies.</summary>
  public Font? Font { get; private set; }

  /// <summary>The last text color pushed by the core; <see cref="Color.Empty"/> = platform default.</summary>
  public Color ForeColor { get; private set; }

  /// <summary>The last background color pushed by the core; <see cref="Color.Empty"/> = platform default.</summary>
  public Color BackColor { get; private set; }

  /// <summary>The last cursor pushed by the core, or null while the platform default applies.</summary>
  public Cursor? Cursor { get; private set; }

  private Point _screenOrigin;
  private bool _screenOriginPinned;

  /// <summary>
  /// Pins where this surface's client origin sits on the fake screen. A surface that was never
  /// pinned has no screen position of its own: it derives one from its bounds plus every ancestor's,
  /// up to the nearest pinned surface or the top level — exactly like a real widget hierarchy.
  /// Pinning is therefore a fixture shortcut that says "this surface is known to be here", and
  /// everything nested below it still resolves through the chain.
  /// </summary>
  public Point ScreenOrigin {
    get => _screenOrigin;
    set {
      _screenOrigin = value;
      _screenOriginPinned = true;
    }
  }

  /// <inheritdoc/>
  public event EventHandler<MouseEventArgs>? PointerMove;

  /// <inheritdoc/>
  public event EventHandler? PointerLeave;

  /// <summary>Simulates the pointer moving over this peer — the fake's stand-in for a native
  /// motion event, so hover-driven behavior is assertable without a display.</summary>
  public void RaisePointerMove(int x, int y)
      => this.PointerMove?.Invoke(this, new MouseEventArgs(MouseButtons.None, x, y, 0));

  protected void RaisePointerMove(MouseEventArgs move) => this.PointerMove?.Invoke(this, move);

  /// <summary>Simulates the pointer leaving this peer.</summary>
  public void RaisePointerLeave() => this.PointerLeave?.Invoke(this, EventArgs.Empty);

  /// <inheritdoc/>
  public event EventHandler<ContextMenuRequestedEventArgs>? ContextMenuRequested;

  /// <summary>Simulates a right-click / Menu-key context-menu request at a client-space point — the
  /// fake's stand-in for the native <c>WM_CONTEXTMENU</c> / button-3 press. Returns whether the core
  /// opened a menu, exactly as a real peer reads back to suppress the widget's own default menu.</summary>
  public bool RaiseContextMenu(int x, int y) {
    if (this.ContextMenuRequested is not { } handler)
      return false;

    var args = new ContextMenuRequestedEventArgs(new Point(x, y));
    handler(this, args);
    return args.Handled;
  }

  /// <summary>The platform tip text last asked for, or null while no tip is up — the fake's record
  /// of <see cref="IControlPeer.ShowToolTip"/>.</summary>
  public string? ToolTipText { get; private set; }

  /// <inheritdoc/>
  public void ShowToolTip(string? text) => this.ToolTipText = string.IsNullOrEmpty(text) ? null : text;

  /// <summary>Records the container that adopted this peer — the chain that
  /// <see cref="PointToScreen"/>, input routing and effective visibility all walk.</summary>
  internal void AttachTo(HeadlessPeer parent) => this.ParentPeer = parent;

  /// <summary>The child surfaces this peer hosts; empty for a leaf.</summary>
  internal virtual IReadOnlyList<IControlPeer> ChildPeers => [];

  /// <summary>The owning backend, wired by tracking — lets <see cref="Focus"/> drive the
  /// backend-wide focus simulation.</summary>
  internal HeadlessBackend? Owner { get; set; }

  /// <summary>
  /// The peer this one was parented into, recorded by <see cref="IContainerPeer.AddChild"/>.
  /// Deliberately modelled: the real backends nest native widgets, so hiding a container hides its
  /// subtree implicitly and masks a core that forgets to re-push a descendant's visibility. The
  /// fake refuses to mask it — it keeps <see cref="Visible"/> as the value the core actually
  /// pushed and exposes the composed truth separately as <see cref="EffectivelyVisible"/>.
  /// </summary>
  public HeadlessPeer? ParentPeer { get; internal set; }

  /// <summary>
  /// Whether this peer would really be on screen: its own pushed visibility AND every ancestor's.
  /// A descendant the core never re-showed reports <see langword="false"/> here even though its
  /// own <see cref="Visible"/> flag says otherwise, which is what makes "expanding restores every
  /// descendant" assertable.
  /// </summary>
  public bool EffectivelyVisible {
    get {
      for (var peer = this; peer is not null; peer = peer.ParentPeer)
        if (!peer.Visible)
          return false;

      return true;
    }
  }

  /// <summary>Every value the core pushed through <see cref="SetVisible"/>, in order — so a test
  /// can tell "never re-pushed" apart from "re-pushed with the same value".</summary>
  public List<bool> VisiblePushes { get; } = [];

  /// <summary>Whether <see cref="Focus"/> was called on this peer.</summary>
  public bool FocusRequested { get; private set; }

  public event EventHandler? GotFocus;
  public event EventHandler? LostFocus;

  public void SetBounds(Rectangle bounds) => this.Bounds = bounds;
  public void SetText(string text) => this.Text = text;

  public void SetVisible(bool visible) {
    this.Visible = visible;
    this.VisiblePushes.Add(visible);
  }

  public void SetEnabled(bool enabled) => this.Enabled = enabled;
  public void SetFont(Font font) => this.Font = font;

  /// <summary>The application's theme this peer was given last.</summary>
  public ITheme? Theme { get; private set; }

  public bool SetTheme(ITheme? theme) {
    this.Theme = theme;
    return HeadlessBackend.WidgetsWearThemes;
  }

  public void SetColors(Color foreColor, Color backColor) {
    this.ForeColor = foreColor;
    this.BackColor = backColor;
  }

  public void SetCursor(Cursor cursor) => this.Cursor = cursor;

  /// <summary>
  /// Maps a client point to fake-screen coordinates the way a real backend does: accumulate this
  /// surface's own origin and every ancestor's on the way up, then add the top-level's
  /// <see cref="ScreenOrigin"/>. A fake that ignored the ancestor chain would report the same screen
  /// point for a control and for its deeply nested child, and every placement bug that depends on
  /// nesting — a context menu or drop-down opening at the wrong spot — would pass unnoticed.
  /// </summary>
  public Point PointToScreen(Point clientPoint) {
    var x = clientPoint.X;
    var y = clientPoint.Y;
    for (var peer = this; peer is not null; peer = peer.ParentPeer) {
      if (peer._screenOriginPinned || peer.ParentPeer is null) {
        x += peer._screenOrigin.X;
        y += peer._screenOrigin.Y;
        break;
      }

      x += peer.Bounds.X;
      y += peer.Bounds.Y;
    }

    return new(x, y);
  }

  /// <summary>
  /// Resolves the surface that owns an input point given in this surface's client space: the
  /// topmost visible descendant whose bounds contain it, with the point re-expressed in that
  /// surface's own client space.
  /// </summary>
  /// <remarks>
  /// This is the routing contract every real backend implements and the fake used not to model at
  /// all. A windowing system hands the event to exactly one surface — the innermost one under the
  /// pointer — and to nobody else; an ancestor never sees a child's event, and above all never sees
  /// it still carrying the child's untranslated coordinates. Tests that dispatch through
  /// <see cref="RouteMouseDown"/> and friends can therefore prove input does not leak up the tree.
  /// </remarks>
  internal (HeadlessCanvasPeer? Target, Point Location) Route(Point clientPoint) {
    var container = this;
    var point = clientPoint;
    var target = this as HeadlessCanvasPeer;
    for (var descended = true; descended;) {
      descended = false;
      var children = container.ChildPeers;

      // Last added sits on top, so it is the first candidate an event would land on.
      for (var i = children.Count - 1; i >= 0; --i) {
        if (children[i] is not HeadlessCanvasPeer child || !child.Visible || !child.Bounds.Contains(point))
          continue;

        point = new(point.X - child.Bounds.X, point.Y - child.Bounds.Y);
        container = child;
        target = child;
        descended = true;
        break;
      }
    }

    return (target, point);
  }

  /// <summary>Delivers a press to the surface that owns the point, and to that surface only.</summary>
  internal (HeadlessCanvasPeer? Target, Point Location) RouteMouseDown(Point clientPoint, MouseButtons button = MouseButtons.Left) {
    var route = this.Route(clientPoint);
    route.Target?.RaiseMouseDown(route.Location.X, route.Location.Y, button);
    return route;
  }

  /// <summary>Delivers a release to the surface that owns the point, and to that surface only.</summary>
  internal (HeadlessCanvasPeer? Target, Point Location) RouteMouseUp(Point clientPoint, MouseButtons button = MouseButtons.Left) {
    var route = this.Route(clientPoint);
    route.Target?.RaiseMouseUp(route.Location.X, route.Location.Y, button);
    return route;
  }

  /// <summary>Delivers a move to the surface that owns the point, and to that surface only.</summary>
  internal (HeadlessCanvasPeer? Target, Point Location) RouteMouseMove(Point clientPoint) {
    var route = this.Route(clientPoint);
    route.Target?.RaiseMouseMove(route.Location.X, route.Location.Y);
    return route;
  }

  /// <summary>Records the request and moves the backend's simulated focus here, so the previous
  /// peer loses focus before this one gains it — exactly like a real windowing system.</summary>
  public void Focus() {
    this.FocusRequested = true;
    this.Owner?.SetSimulatedFocus(this);
  }

  /// <summary>Raises <see cref="GotFocus"/> as the platform would.</summary>
  public void RaiseGotFocus() => this.GotFocus?.Invoke(this, EventArgs.Empty);

  /// <summary>Raises <see cref="LostFocus"/> as the platform would.</summary>
  public void RaiseLostFocus() => this.LostFocus?.Invoke(this, EventArgs.Empty);

  /// <summary>How often the core disposed this peer — a peer must be released exactly once.</summary>
  public int DisposeCount { get; private set; }

  public void Dispose() {
    this.Disposed = true;
    ++this.DisposeCount;
  }
}

internal sealed partial class HeadlessWindowPeer(HeadlessBackend? backend = null) : HeadlessPeer, IWindowPeer {
  public List<IControlPeer> Children { get; } = [];
  public bool Shown { get; private set; }

  /// <summary>Whether <see cref="RunModal"/> ran this window as a modal dialog.</summary>
  public bool WasModal { get; private set; }

  /// <summary>The owner peer <see cref="RunModal"/> received, or null.</summary>
  public IWindowPeer? ModalOwner { get; private set; }

  /// <summary>How often <see cref="Close"/> was called.</summary>
  public int CloseCount { get; private set; }

  // Window-management state, recorded exactly as the core pushes it.
  public FormBorderStyle BorderStyle { get; private set; } = FormBorderStyle.Sizable;
  public FormWindowState WindowState { get; private set; }
  public bool MinimizeBox { get; private set; } = true;
  public bool MaximizeBox { get; private set; } = true;
  public Size MinimumSize { get; private set; }
  public Size MaximumSize { get; private set; }
  public int IconWidth { get; private set; }
  public int IconHeight { get; private set; }
  public int[]? IconPixels { get; private set; }
  public bool TopMost { get; private set; }
  public double Opacity { get; private set; } = 1d;

  /// <summary>Every window-management Set* call, in the order it arrived — the echo detector.</summary>
  public List<string> Calls { get; } = [];

  public event EventHandler<System.ComponentModel.CancelEventArgs>? CloseRequested;
  public event EventHandler? Closed;
  public event EventHandler<Rectangle>? BoundsChangedByUser;
  public event EventHandler<FormWindowState>? WindowStateChanged;

  /// <inheritdoc/>
  internal override IReadOnlyList<IControlPeer> ChildPeers => this.Children;

  public void AddChild(IControlPeer child) {
    this.Children.Add(child);
    (child as HeadlessPeer)?.AttachTo(this);
  }

  public void RemoveChild(IControlPeer child) => this.Children.Remove(child);

  public void Show() => this.Shown = true;

  /// <summary>Whether the window was shown without taking the focus.</summary>
  public bool ShownWithoutActivation { get; private set; }

  public void ShowWithoutActivation() {
    this.Shown = true;
    this.ShownWithoutActivation = true;
  }

  /// <summary>How many times the core asked the window to come to the front.</summary>
  public int ActivateCount { get; private set; }

  public void Activate() => ++this.ActivateCount;

  public void SetBorderStyle(FormBorderStyle borderStyle) {
    this.BorderStyle = borderStyle;
    this.Calls.Add($"borderStyle={borderStyle}");
  }

  public void SetWindowState(FormWindowState state) {
    this.WindowState = state;
    this.Calls.Add($"state={state}");
  }

  public void SetMinimizeBox(bool visible) {
    this.MinimizeBox = visible;
    this.Calls.Add($"minimizeBox={visible}");
  }

  public void SetMaximizeBox(bool visible) {
    this.MaximizeBox = visible;
    this.Calls.Add($"maximizeBox={visible}");
  }

  public void SetSizeLimits(Size minimum, Size maximum) {
    this.MinimumSize = minimum;
    this.MaximumSize = maximum;
    this.Calls.Add($"sizeLimits={minimum.Width}x{minimum.Height},{maximum.Width}x{maximum.Height}");
  }

  public void SetIcon(int width, int height, ReadOnlySpan<int> argb) {
    this.IconWidth = width;
    this.IconHeight = height;
    this.IconPixels = argb.ToArray();
    this.Calls.Add($"icon={width}x{height}");
  }

  public void SetTopMost(bool topMost) {
    this.TopMost = topMost;
    this.Calls.Add($"topMost={topMost}");
  }

  /// <summary>The owner the last <see cref="SetOwner"/> handed over.</summary>
  public IWindowPeer? LastOwner { get; private set; }

  public void SetOwner(IWindowPeer? owner) {
    this.LastOwner = owner;
    this.Calls.Add(owner is null ? "owner=none" : "owner=set");
  }

  public bool QuitsOnClose { get; private set; } = true;

  public void SetQuitsOnClose(bool quits) {
    this.QuitsOnClose = quits;
    this.Calls.Add($"quitsOnClose={quits}");
  }

  public void SetOpacity(double opacity) {
    this.Opacity = opacity;
    this.Calls.Add($"opacity={opacity}");
  }

  /// <summary>The background image last handed to the window, or null for none.</summary>
  public IImage? BackgroundImage { get; private set; }

  /// <summary>The layout the background image was handed over with.</summary>
  public ImageLayout BackgroundImageLayout { get; private set; }

  /// <summary>The area handed over for the background image; empty for the whole client.</summary>
  public Rectangle BackgroundImageArea { get; private set; }

  public void SetBackgroundImageArea(Rectangle area) => this.BackgroundImageArea = area;

  public void SetBackgroundImage(IImage? image, ImageLayout layout) {
    this.BackgroundImage = image;
    this.BackgroundImageLayout = layout;
    this.Calls.Add(image is null ? "backgroundImage=none" : $"backgroundImage={image.Width}x{image.Height},{layout}");
  }

  /// <summary>Reports a native move/resize as the platform would (no <see cref="IControlPeer.SetBounds"/> involved).</summary>
  public void FireBoundsChanged(Rectangle bounds) => this.BoundsChangedByUser?.Invoke(this, bounds);

  public event EventHandler? MoveSizeStarted;
  public event EventHandler? MoveSizeEnded;
  public event EventHandler<MouseEventArgs>? MouseWheel;

  /// <summary>Reports a turn of the wheel no native child took.</summary>
  public void RaiseMouseWheel(int delta, int x = 0, int y = 0)
      => this.MouseWheel?.Invoke(this, new MouseEventArgs(MouseButtons.None, x, y, delta));

  /// <summary>The user grabs the window's frame to move or resize it.</summary>
  public void FireMoveSizeStarted() => this.MoveSizeStarted?.Invoke(this, EventArgs.Empty);

  /// <summary>The user releases the window.</summary>
  public void FireMoveSizeEnded() => this.MoveSizeEnded?.Invoke(this, EventArgs.Empty);

  /// <inheritdoc/>
  public UICues UICues { get; set; } = UICues.Shown;

  public event EventHandler<UICuesEventArgs>? UICuesChanged;

  /// <summary>The window shows <paramref name="shown"/> now, as the platform reports a cue change.</summary>
  public void FireUICuesChanged(UICues shown) {
    var changed = (this.UICues ^ shown) & UICues.Shown;
    this.UICues = shown;
    this.UICuesChanged?.Invoke(this, new UICuesEventArgs(shown | (UICues)((int)changed << 2)));
  }

  /// <summary>Reports a native minimize/maximize/restore as the platform would.</summary>
  public void FireWindowStateChanged(FormWindowState state) {
    this.WindowState = state;
    this.WindowStateChanged?.Invoke(this, state);
  }

  /// <summary>Records the modality, then hands control to the test's
  /// <see cref="HeadlessBackend.ModalAction"/> — the stand-in for the nested native loop, inside
  /// which test code closes the dialog.</summary>
  public void RunModal(IWindowPeer? owner) {
    this.WasModal = true;
    this.ModalOwner = owner;
    this.Shown = true;
    backend?.ModalAction?.Invoke(this);
  }

  /// <summary>Closes the window as the native close button would: runs the
  /// <see cref="CloseRequested"/> veto, then hides the window and raises <see cref="Closed"/> —
  /// or leaves it open when a subscriber cancelled.</summary>
  public void Close() {
    ++this.CloseCount;
    if (this.RaiseCloseRequested())
      return;

    this.Shown = false;
    this.RaiseClosed();
  }

  /// <summary>Who the platform says asks for the next close; <see cref="CloseReason.None"/> for the user.</summary>
  public CloseReason CloseReason { get; set; }

  /// <summary>Raises <see cref="CloseRequested"/> and reports whether a subscriber vetoed the close.</summary>
  public bool RaiseCloseRequested() {
    var args = new WindowCloseRequestedEventArgs(this.CloseReason);
    this.CloseRequested?.Invoke(this, args);
    return args.Cancel;
  }

  public void RaiseClosed() => this.Closed?.Invoke(this, EventArgs.Empty);

  // The caption, taskbar and chrome settings (#455), recorded as the core pushes them.
  public bool ControlBox { get; private set; } = true;
  public bool HelpButton { get; private set; }
  public bool ShowIcon { get; private set; } = true;
  public bool ShowInTaskbar { get; private set; } = true;
  public bool SizeGrip { get; private set; }
  public Color TransparencyKey { get; private set; }
  public ScreenCaptureMode ScreenCaptureMode { get; private set; }
  public Rectangle MaximizedBounds { get; private set; }
  public (Color Border, Color CaptionBack, Color CaptionText) ChromeColors { get; private set; }
  public FormCornerPreference CornerPreference { get; private set; }

  public void SetControlBox(bool visible) {
    this.ControlBox = visible;
    this.Calls.Add($"controlBox={visible}");
  }

  public void SetHelpButton(bool visible) {
    this.HelpButton = visible;
    this.Calls.Add($"helpButton={visible}");
  }

  public void SetShowIcon(bool visible) {
    this.ShowIcon = visible;
    this.Calls.Add($"showIcon={visible}");
  }

  public void SetShowInTaskbar(bool visible) {
    this.ShowInTaskbar = visible;
    this.Calls.Add($"showInTaskbar={visible}");
  }

  public void SetSizeGrip(bool visible) {
    this.SizeGrip = visible;
    this.Calls.Add($"sizeGrip={visible}");
  }

  public void SetTransparencyKey(Color key) {
    this.TransparencyKey = key;
    this.Calls.Add($"transparencyKey={key.Name}");
  }

  public void SetScreenCaptureMode(ScreenCaptureMode mode) {
    this.ScreenCaptureMode = mode;
    this.Calls.Add($"screenCapture={mode}");
  }

  public void SetMaximizedBounds(Rectangle bounds) {
    this.MaximizedBounds = bounds;
    this.Calls.Add($"maximizedBounds={bounds}");
  }

  public void SetChromeColors(Color border, Color captionBack, Color captionText) {
    this.ChromeColors = (border, captionBack, captionText);
    this.Calls.Add($"chrome={border.Name},{captionBack.Name},{captionText.Name}");
  }

  public void SetCornerPreference(FormCornerPreference preference) {
    this.CornerPreference = preference;
    this.Calls.Add($"corners={preference}");
  }

  public event EventHandler? Activated;
  public event EventHandler? Deactivated;
  public event EventHandler<System.ComponentModel.CancelEventArgs>? HelpButtonClicked;
  public event EventHandler<DpiChangedEventArgs>? DpiChanged;
  public event EventHandler<InputLanguageChangingEventArgs>? InputLanguageChanging;
  public event EventHandler<InputLanguageChangedEventArgs>? InputLanguageChanged;

  /// <summary>The window becomes the active window.</summary>
  public void FireActivated() => this.Activated?.Invoke(this, EventArgs.Empty);

  /// <summary>The window stops being the active window.</summary>
  public void FireDeactivated() => this.Deactivated?.Invoke(this, EventArgs.Empty);

  /// <summary>The user clicks the caption's help button; returns whether a handler cancelled the help mode.</summary>
  public bool FireHelpButtonClicked() {
    var e = new System.ComponentModel.CancelEventArgs();
    this.HelpButtonClicked?.Invoke(this, e);
    return e.Cancel;
  }

  /// <summary>The window moved to a display of another DPI; returns the arguments the handlers saw.</summary>
  public DpiChangedEventArgs FireDpiChanged(int oldDpi, int newDpi, Rectangle suggested) {
    var e = new DpiChangedEventArgs(oldDpi, newDpi, suggested);
    this.DpiChanged?.Invoke(this, e);
    return e;
  }

  /// <summary>The user asks for another keyboard language; returns whether a handler refused it.</summary>
  public bool FireInputLanguageChanging(InputLanguage language) {
    var e = new InputLanguageChangingEventArgs(language, true);
    this.InputLanguageChanging?.Invoke(this, e);
    return e.Cancel;
  }

  /// <summary>The keyboard language changed.</summary>
  public void FireInputLanguageChanged(InputLanguage language) => this.InputLanguageChanged?.Invoke(this, new(language, 1));

  /// <summary>When set, <see cref="InvokeWhenPainted"/> holds the action until <see cref="FirePainted"/>, as a real window does until its first frame.</summary>
  public bool DefersPaint { get; set; }

  private Action? _whenPainted;

  public void InvokeWhenPainted(Action action) {
    this.Calls.Add("whenPainted");
    if (this.DefersPaint)
      _whenPainted += action;
    else
      action();
  }

  /// <summary>The window paints its first frame.</summary>
  public void FirePainted() {
    var pending = _whenPainted;
    _whenPainted = null;
    pending?.Invoke();
  }
}

internal sealed class HeadlessButtonPeer : HeadlessPeer, IButtonPeer, ISpaceClickPeer {
  void ISpaceClickPeer.ClickOnSpaceRelease() => this.RaiseClicked();

  public IImage? Image { get; private set; }
  public ContentAlignment ImageAlign { get; private set; }
  public TextImageRelation ImageRelation { get; private set; }

  /// <summary>Whether the form marked this button as its default (accept) button.</summary>
  public bool IsDefault { get; private set; }

  public event EventHandler? Clicked;

  public void SetDefault(bool isDefault) => this.IsDefault = isDefault;

  public void SetImage(IImage? image, ContentAlignment imageAlign, TextImageRelation relation) {
    this.Image = image;
    this.ImageAlign = imageAlign;
    this.ImageRelation = relation;
  }

  public void RaiseClicked() => this.Clicked?.Invoke(this, EventArgs.Empty);
}

internal sealed partial class HeadlessLabelPeer : HeadlessPeer, ILabelPeer {
  public bool WordWrap { get; private set; }
  public void SetWordWrap(bool wrap) => this.WordWrap = wrap;
  public ContentAlignment TextAlign { get; private set; }
  public BorderStyle BorderStyle { get; private set; }
  public bool UseMnemonic { get; private set; } = true;
  public IImage? Image { get; private set; }
  public ContentAlignment ImageAlign { get; private set; }

  public void SetTextAlign(ContentAlignment alignment) => this.TextAlign = alignment;
  public void SetBorderStyle(BorderStyle borderStyle) => this.BorderStyle = borderStyle;
  public void SetUseMnemonic(bool useMnemonic) => this.UseMnemonic = useMnemonic;
  public bool AutoEllipsis { get; private set; }
  public void SetAutoEllipsis(bool autoEllipsis) => this.AutoEllipsis = autoEllipsis;

  public void SetImage(IImage? image, ContentAlignment imageAlign) {
    this.Image = image;
    this.ImageAlign = imageAlign;
  }
}

/// <summary>A text-box peer that records every edit-specific setting and lets tests simulate user edits.</summary>
internal partial class HeadlessTextBoxPeer : HeadlessPeer, ITextBoxPeer {
  public bool Multiline { get; private set; }
  public string Placeholder { get; private set; } = string.Empty;
  public char PasswordChar { get; private set; }
  public bool ReadOnly { get; private set; }
  public int MaxLength { get; private set; }
  public int SelectionStart { get; private set; }
  public int SelectionLength { get; private set; }

  /// <summary>Every textbox-specific Set* call, in the order it arrived.</summary>
  public List<string> Calls { get; } = [];

  public event EventHandler? TextChangedByUser;

  public event EventHandler<KeyEventArgs>? KeyDown;

  public event EventHandler<KeyPressEventArgs>? KeyPress;

  public event EventHandler<KeyEventArgs>? KeyUp;

  public void SetMultiline(bool multiline) {
    this.Multiline = multiline;
    this.Calls.Add($"multiline={multiline}");
  }

  public void SetPlaceholder(string placeholder) {
    this.Placeholder = placeholder;
    this.Calls.Add($"placeholder={placeholder}");
  }

  public void SetPasswordChar(char passwordChar) {
    this.PasswordChar = passwordChar;
    this.Calls.Add($"passwordChar={passwordChar}");
  }

  public void SetReadOnly(bool readOnly) {
    this.ReadOnly = readOnly;
    this.Calls.Add($"readOnly={readOnly}");
  }

  public void SetMaxLength(int maxLength) {
    this.MaxLength = maxLength;
    this.Calls.Add($"maxLength={maxLength}");
  }

  public bool HasFrame { get; private set; } = true;

  public void SetHasFrame(bool hasFrame) {
    this.HasFrame = hasFrame;
    this.Calls.Add($"hasFrame={hasFrame}");
  }

  public ContentAlignment TextAlign { get; private set; } = ContentAlignment.MiddleLeft;

  public void SetTextAlign(ContentAlignment alignment) {
    this.TextAlign = alignment;
    this.Calls.Add($"textAlign={alignment}");
  }

  public void SetSelection(int start, int length) {
    this.SelectionStart = start;
    this.SelectionLength = length;
    this.Calls.Add($"selection={start},{length}");
  }

  public bool WordWrap { get; private set; } = true;

  public void SetWordWrap(bool wordWrap) {
    this.WordWrap = wordWrap;
    this.Calls.Add($"wordWrap={wordWrap}");
  }

  public ScrollBars ScrollBars { get; private set; }

  public bool ScrollBarsForced { get; private set; }

  public void SetScrollBars(ScrollBars scrollBars, bool forced) {
    this.ScrollBars = scrollBars;
    this.ScrollBarsForced = forced;
    this.Calls.Add($"scrollBars={scrollBars},{forced}");
  }

  public bool HideSelection { get; private set; } = true;

  public void SetHideSelection(bool hideSelection) {
    this.HideSelection = hideSelection;
    this.Calls.Add($"hideSelection={hideSelection}");
  }

  public bool ShortcutsEnabled { get; private set; } = true;

  public void SetShortcutsEnabled(bool enabled) {
    this.ShortcutsEnabled = enabled;
    this.Calls.Add($"shortcutsEnabled={enabled}");
  }

  public (int Start, int Length) GetSelection() => (this.SelectionStart, this.SelectionLength);

  public string GetText() => this.Text;

  /// <summary>
  /// Whether the peer edits like a Win32 <c>EDIT</c>: it replaces the selection itself and keeps a one-level undo
  /// buffer of those edits. Off, it is a widget without either (GTK 3), and the core does both.
  /// </summary>
  public bool NativeEditing { get; set; }

  /// <summary>The text the native undo buffer goes back to, while <see cref="NativeEditing"/>.</summary>
  private string? _nativeUndo;

  public bool ReplaceSelection(string text) {
    if (!this.NativeEditing)
      return false;

    this.Calls.Add($"replaceSelection={text}");
    var start = Math.Clamp(this.SelectionStart, 0, this.Text.Length);
    var length = Math.Clamp(this.SelectionLength, 0, this.Text.Length - start);
    _nativeUndo = this.Text;
    this.SimulateUserInput(string.Concat(this.Text.AsSpan(0, start), text, this.Text.AsSpan(start + length)), start);
    this.SelectionStart = start + text.Length;
    return true;
  }

  public bool HasUndo => this.NativeEditing;

  public bool CanUndo => _nativeUndo is not null;

  public void Undo() {
    this.Calls.Add("undo");
    if (_nativeUndo is not { } restored)
      return;

    _nativeUndo = this.Text;
    this.SimulateUserInput(restored, 0);
  }

  public void ClearUndo() {
    this.Calls.Add("clearUndo");
    _nativeUndo = null;
  }

  public void ScrollToCaret() => this.Calls.Add("scrollToCaret");

  /// <summary>Simulates the user replacing the widget's content, leaving the caret at the end.</summary>
  public void SimulateUserInput(string text)
      => this.SimulateUserInput(text, text.Length);

  /// <summary>
  /// Simulates the user editing the widget's content, reporting <paramref name="caret"/> as the
  /// place the edit began — the convention <see cref="ITextBoxPeer.GetSelection"/> promises for the
  /// duration of a change, and the only way to express which edit produced a candidate when the
  /// text alone is ambiguous.
  /// </summary>
  public void SimulateUserInput(string text, int caret) {
    this.SetText(text);
    this.SelectionStart = caret;
    this.SelectionLength = 0;
    this.TextChangedByUser?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>
  /// Simulates keystrokes typed at the caret, as the native editor would apply them: each one replaces the
  /// selection, and the caret moves past it unless the core placed it itself while handling the change.
  /// </summary>
  public void SimulateTyping(string characters) {
    foreach (var offered in characters) {
      if (this.OfferKeyPress(offered) is not { } c)
        continue;

      var caret = Math.Clamp(this.SelectionStart, 0, this.Text.Length);
      var length = Math.Clamp(this.SelectionLength, 0, this.Text.Length - caret);
      var placed = this.Calls.Count;
      this.SimulateUserInput(string.Concat(this.Text.AsSpan(0, caret), c.ToString(), this.Text.AsSpan(caret + length)), caret);
      if (!this.Calls.Skip(placed).Any(call => call.StartsWith("selection=", StringComparison.Ordinal)))
        this.SelectionStart = caret + 1;
    }
  }

  /// <summary>Simulates a key pressed inside the widget; returns whether a handler consumed it.</summary>
  public bool SimulateKeyDown(Keys key, KeyModifiers modifiers = KeyModifiers.None) {
    var args = new KeyEventArgs(key, modifiers);
    this.KeyDown?.Invoke(this, args);
    return args.Handled;
  }

  public void DiscardTypedCharacter() => this.Calls.Add("discardTypedCharacter");

  /// <summary>Simulates a key released inside the widget; returns whether a handler consumed it.</summary>
  public bool SimulateKeyUp(Keys key, KeyModifiers modifiers = KeyModifiers.None) {
    var args = new KeyEventArgs(key, modifiers);
    this.KeyUp?.Invoke(this, args);
    return args.Handled;
  }

  /// <summary>
  /// Offers a typed character as <see cref="ITextBoxPeer.KeyPress"/> promises: the character to insert, which a
  /// handler may have replaced, or <see langword="null"/> when a handler kept it out.
  /// </summary>
  public char? OfferKeyPress(char c) {
    if (this.KeyPress is not { } handler)
      return c;

    var args = new KeyPressEventArgs(c);
    handler(this, args);
    return args.Handled ? null : args.KeyChar;
  }

  /// <summary>
  /// Simulates one keystroke as a native editor delivers it: the key goes down, its character is offered and,
  /// unless a handler took the key or the character, typed (a control character is offered and never inserted),
  /// and the key comes up.
  /// </summary>
  public void SimulateKeystroke(Keys key, char typed, KeyModifiers modifiers = KeyModifiers.None) {
    if (!this.SimulateKeyDown(key, modifiers)) {
      if (char.IsControl(typed))
        this.OfferKeyPress(typed);
      else
        this.SimulateTyping(typed.ToString());
    }

    this.SimulateKeyUp(key, modifiers);
  }

  /// <summary>
  /// Simulates an input method committing <paramref name="text"/>: every character is offered, and what the
  /// handlers let through goes in as the one edit the commit is.
  /// </summary>
  public void SimulateImeCommit(string text) {
    var accepted = new System.Text.StringBuilder(text.Length);
    foreach (var offered in text)
      if (this.OfferKeyPress(offered) is { } c)
        accepted.Append(c);

    if (accepted.Length != 0)
      this.SimulatePaste(accepted.ToString());
  }

  /// <summary>Simulates the user pasting (or dropping) <paramref name="text"/> over the selection: no character is offered.</summary>
  public void SimulatePaste(string text) {
    var caret = Math.Clamp(this.SelectionStart, 0, this.Text.Length);
    var length = Math.Clamp(this.SelectionLength, 0, this.Text.Length - caret);
    this.SimulateUserInput(string.Concat(this.Text.AsSpan(0, caret), text, this.Text.AsSpan(caret + length)), caret);
    this.SelectionStart = caret + text.Length;
  }
}

/// <summary>
/// A rich-text peer that records every formatting call together with the selection it applied to,
/// keeps the last document set through RTF, and round-trips <see cref="GetRtf"/> through the core
/// <see cref="RtfSerializer"/> — the reference implementation of the RTF-less platform contract.
/// </summary>
internal sealed partial class HeadlessRichTextBoxPeer : HeadlessTextBoxPeer, IRichTextBoxPeer {
  private RichDocument? _document;

  /// <summary>The language options the core sent, or <see langword="null"/> before any; while
  /// <see cref="KeepsLanguageOptions"/> the peer also answers with them, as the Win32 rich edit does.</summary>
  public int? LanguageOptions { get; private set; }

  /// <summary>Whether the peer reports its language options back, standing in for a widget that holds them.</summary>
  public bool KeepsLanguageOptions { get; set; }

  public void SetLanguageOptions(int options) => this.LanguageOptions = options;

  public int? GetLanguageOptions() => this.KeepsLanguageOptions ? this.LanguageOptions : null;

  /// <summary>What <see cref="IRichTextBoxPeer.CanRedo"/> answers, standing in for a widget's own history.</summary>
  public bool NativeRedo { get; set; }

  /// <summary>What <see cref="IRichTextBoxPeer.UndoActionId"/> answers.</summary>
  public int NativeUndoAction { get; set; }

  /// <summary>What <see cref="IRichTextBoxPeer.RedoActionId"/> answers.</summary>
  public int NativeRedoAction { get; set; }

  public bool CanRedo => this.NativeRedo;

  public void Redo() => this.Calls.Add("redo");

  public int UndoActionId => this.NativeUndoAction;

  public int RedoActionId => this.NativeRedoAction;

  /// <summary>Every rich-specific call, in order, formatted as <c>name=value@selectionStart,selectionLength</c>.</summary>
  public List<string> RichCalls { get; } = [];

  public bool DetectUrls { get; private set; }
  public float Zoom { get; private set; } = 1f;

  public event EventHandler<LinkClickedEventArgs>? LinkClicked;

  public void SetSelectionStyle(FontStyle style, bool enabled)
      => this.RichCalls.Add($"style={style},{enabled}@{this.SelectionStart},{this.SelectionLength}");

  public void SetSelectionColor(Color color)
      => this.RichCalls.Add($"color=#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}@{this.SelectionStart},{this.SelectionLength}");

  public void SetSelectionFontSize(float sizeInPoints)
      => this.RichCalls.Add($"fontSize={sizeInPoints}@{this.SelectionStart},{this.SelectionLength}");

  public void SetSelectionAlignment(ContentAlignment alignment)
      => this.RichCalls.Add($"alignment={alignment}@{this.SelectionStart},{this.SelectionLength}");

  public void SetSelectionBullet(bool bullet)
      => this.RichCalls.Add($"bullet={bullet}@{this.SelectionStart},{this.SelectionLength}");

  public void SetDetectUrls(bool detectUrls) {
    this.DetectUrls = detectUrls;
    this.RichCalls.Add($"detectUrls={detectUrls}");
  }

  public void SetZoom(float factor) {
    this.Zoom = factor;
    this.RichCalls.Add($"zoom={factor}");
  }

  public string GetRtf() => RtfSerializer.Write(_document ?? RichDocument.FromPlainText(this.GetText()));

  public void SetRtf(string rtf) {
    _document = RtfSerializer.Parse(rtf);
    this.SimulateUserInput(_document.ToPlainText());
  }

  /// <summary>Raises <see cref="LinkClicked"/> as the platform would when the user activates a link.</summary>
  public void FireLinkClicked(string linkText, int start = 0, int length = 0) => this.LinkClicked?.Invoke(this, new(linkText, start, length));

  public bool AutoWordSelection { get; private set; }
  public int BulletIndent { get; private set; }
  public bool? EnableAutoDragDrop { get; private set; }
  public int RightMargin { get; private set; }
  public bool ShowSelectionMargin { get; private set; }

  public void SetAutoWordSelection(bool enabled) {
    this.AutoWordSelection = enabled;
    this.RichCalls.Add($"autoWordSelection={enabled}");
  }

  public void SetBulletIndent(int pixels) {
    this.BulletIndent = pixels;
    this.RichCalls.Add($"bulletIndent={pixels}");
  }

  public void SetEnableAutoDragDrop(bool enabled) {
    this.EnableAutoDragDrop = enabled;
    this.RichCalls.Add($"enableAutoDragDrop={enabled}");
  }

  public void SetRightMargin(int pixels) {
    this.RightMargin = pixels;
    this.RichCalls.Add($"rightMargin={pixels}");
  }

  public void SetShowSelectionMargin(bool show) {
    this.ShowSelectionMargin = show;
    this.RichCalls.Add($"showSelectionMargin={show}");
  }

  public void SetSelectionProtected(bool protect)
      => this.RichCalls.Add($"protected={protect}@{this.SelectionStart},{this.SelectionLength}");

  public event EventHandler? Protected;
  public event EventHandler? SelectionChanged;
  public event EventHandler? HScroll;
  public event EventHandler? VScroll;
  public event EventHandler<Rectangle>? ContentsResized;

  /// <summary>Raises <see cref="Protected"/> as the widget would after refusing an edit of protected text.</summary>
  public void FireProtected() => this.Protected?.Invoke(this, EventArgs.Empty);

  /// <summary>Raises <see cref="SelectionChanged"/> as the widget would after the caret moved.</summary>
  public void FireSelectionChanged() => this.SelectionChanged?.Invoke(this, EventArgs.Empty);

  /// <summary>Raises <see cref="HScroll"/> as the widget would after the user scrolled sideways.</summary>
  public void FireHScroll() => this.HScroll?.Invoke(this, EventArgs.Empty);

  /// <summary>Raises <see cref="VScroll"/> as the widget would after the user scrolled up or down.</summary>
  public void FireVScroll() => this.VScroll?.Invoke(this, EventArgs.Empty);

  /// <summary>Raises <see cref="ContentsResized"/> as the widget would after the document's extent changed.</summary>
  public void FireContentsResized(Rectangle bounds) => this.ContentsResized?.Invoke(this, bounds);
}

/// <summary>A timer peer that records every Start/Stop and lets tests raise ticks by hand.</summary>
internal sealed partial class HeadlessTimerPeer : ITimerPeer {
  public List<int> StartedIntervals { get; } = [];
  public int StopCount { get; private set; }
  public bool IsRunning { get; private set; }
  public bool Disposed { get; private set; }

  public event EventHandler? Tick;

  public void Start(int intervalMs) {
    this.StartedIntervals.Add(intervalMs);
    this.IsRunning = true;
  }

  public void Stop() {
    ++this.StopCount;
    this.IsRunning = false;
  }

  public void Dispose() {
    this.IsRunning = false;
    this.Disposed = true;
  }

  /// <summary>Raises <see cref="Tick"/> as the platform message loop would.</summary>
  public void FireTick() => this.Tick?.Invoke(this, EventArgs.Empty);
}

/// <summary>A tray-icon peer that records every state push and lets tests raise clicks by hand.</summary>
internal sealed partial class HeadlessNotifyIconPeer : INotifyIconPeer {
  public int IconWidth { get; private set; }
  public int IconHeight { get; private set; }
  public int[]? IconPixels { get; private set; }
  public string ToolTip { get; private set; } = string.Empty;
  public bool Visible { get; private set; }
  public bool Disposed { get; private set; }

  public event EventHandler? Click;
  public event EventHandler? DoubleClick;
  public event EventHandler<MouseEventArgs>? MouseDown;
  public event EventHandler<MouseEventArgs>? MouseMove;
  public event EventHandler<MouseEventArgs>? MouseUp;
  public event EventHandler? BalloonTipShown;
  public event EventHandler? BalloonTipClicked;
  public event EventHandler? BalloonTipClosed;

  /// <summary>Every <see cref="ShowBalloonTip"/> call, in order.</summary>
  public List<(string Title, string Text, ToolTipIcon Icon, int Timeout)> Balloons { get; } = [];

  public void ShowBalloonTip(string title, string text, ToolTipIcon icon, int timeout) => this.Balloons.Add((title, text, icon, timeout));

  /// <summary>Raises a mouse event as the shell would, at a screen position.</summary>
  public void FireMouse(string kind, MouseButtons button, int x, int y) {
    var args = new MouseEventArgs(button, x, y, 0);
    (kind switch { "down" => this.MouseDown, "move" => this.MouseMove, _ => this.MouseUp })?.Invoke(this, args);
  }

  /// <summary>Raises the balloon events as the shell would.</summary>
  public void FireBalloon(string kind)
      => (kind switch { "shown" => this.BalloonTipShown, "clicked" => this.BalloonTipClicked, _ => this.BalloonTipClosed })?.Invoke(this, EventArgs.Empty);

  public void SetIcon(int width, int height, ReadOnlySpan<int> argb) {
    this.IconWidth = width;
    this.IconHeight = height;
    this.IconPixels = argb.ToArray();
  }

  public void SetToolTip(string text) => this.ToolTip = text;

  public void SetVisible(bool visible) => this.Visible = visible;

  public void Dispose() {
    this.Visible = false;
    this.Disposed = true;
  }

  /// <summary>Raises <see cref="Click"/> as a shell primary-button click would.</summary>
  public void FireClick() => this.Click?.Invoke(this, EventArgs.Empty);

  /// <summary>Raises <see cref="DoubleClick"/> as a shell double-click would.</summary>
  public void FireDoubleClick() => this.DoubleClick?.Invoke(this, EventArgs.Empty);
}

internal sealed partial class HeadlessImage(int width, int height, int[]? pixels = null) : IImage {
  public int Width { get; } = width;
  public int Height { get; } = height;

  /// <summary>The ARGB pixels the image was created from, when it came from <see cref="HeadlessBackend.CreateImage"/>.</summary>
  public int[]? Pixels { get; } = pixels;

  /// <summary>Copies <see cref="Pixels"/>, when there are any.</summary>
  public bool TryCopyPixels(Span<int> argb) {
    if (this.Pixels is not { } pixels || argb.Length < pixels.Length)
      return false;

    pixels.CopyTo(argb);
    return true;
  }

  public bool IsDisposed { get; private set; }
  public void Dispose() => this.IsDisposed = true;
}

/// <summary>
/// A recording off-screen surface: its <see cref="Graphics"/> is a <see cref="RecordingGraphics"/> clipped
/// to the bitmap, so a test asserts what was drawn on it. It rasterises nothing, so
/// <see cref="CopyPixels"/> reads back the background it was created with.
/// </summary>
internal sealed partial class HeadlessBitmapSurface : IBitmapSurface {
  private RecordingGraphics? _graphics;

  public HeadlessBitmapSurface(int width, int height, Color background) {
    BitmapSurfaces.Validate(width, height, background);
    this.Width = width;
    this.Height = height;
    this.Background = background;
    _graphics = new RecordingGraphics { Surface = new Rectangle(0, 0, width, height) };
    this.Recording = _graphics;
  }

  public int Width { get; }
  public int Height { get; }
  public Color Background { get; }

  /// <summary>What was drawn on the surface; still readable after it was disposed.</summary>
  public RecordingGraphics Recording { get; }

  public bool IsDisposed => _graphics == null;

  public IGraphics Graphics => _graphics ?? throw new ObjectDisposedException(nameof(HeadlessBitmapSurface));

  public void CopyPixels(Span<int> argb) {
    ObjectDisposedException.ThrowIf(_graphics == null, this);
    BitmapSurfaces.ValidateDestination(argb.Length, this.Width, this.Height);
    argb[..(this.Width * this.Height)].Fill(this.Background.ToArgb());
  }

  public void Dispose() => _graphics = null;
}

/// <summary>A canvas peer that can also drag virtual files natively; created when <see cref="HeadlessBackend.OfferVirtualFileDrag"/> is set.</summary>
internal sealed partial class HeadlessVirtualFileCanvasPeer : HeadlessCanvasPeer, IVirtualFileDragSourcePeer {
  /// <summary>
  /// Scripts the operating-system drag of virtual files, the way <see cref="HeadlessCanvasPeer.NativeFileDrag"/>
  /// scripts the drag of paths; <see langword="null"/> declines.
  /// </summary>
  public Func<VirtualFile[], DragDropEffects, Action<DragDropEffects>, bool>? NativeVirtualFileDrag { get; set; }

  /// <inheritdoc/>
  public bool TryBeginVirtualFileDrag(VirtualFile[] files, DragDropEffects allowedEffects, Action<DragDropEffects> completed)
      => this.NativeVirtualFileDrag?.Invoke(files, allowedEffects, completed) ?? false;
}

/// <summary>A canvas peer whose events tests can raise directly, with a recording graphics surface.</summary>
internal partial class HeadlessCanvasPeer : HeadlessPeer, ICanvasPeer, IFileDragSourcePeer {
  public List<IControlPeer> Children { get; } = [];
  public bool Focusable { get; private set; }
  public int InvalidateCount { get; private set; }

  /// <summary>
  /// Scripts the operating-system file drag. <see langword="null"/> (the default) declines, like a
  /// platform without one; otherwise it runs in place of the native drag with the paths, the allowed
  /// effects and the completion callback, and answers whether the drag started. It may complete at
  /// once, as the modal Win32 drag does, or keep the callback for later, as GTK and macOS do.
  /// </summary>
  public Func<string[], DragDropEffects, Action<DragDropEffects>, bool>? NativeFileDrag { get; set; }

  /// <inheritdoc/>
  public bool TryBeginFileDrag(string[] paths, DragDropEffects allowedEffects, Action<DragDropEffects> completed)
      => this.NativeFileDrag?.Invoke(paths, allowedEffects, completed) ?? false;

  /// <inheritdoc/>
  internal override IReadOnlyList<IControlPeer> ChildPeers => this.Children;

  public void AddChild(IControlPeer child) {
    this.Children.Add(child);
    (child as HeadlessPeer)?.AttachTo(this);
  }

  public void RemoveChild(IControlPeer child) => this.Children.Remove(child);

  /// <summary>Raises a child above its siblings: the last child is the topmost, as on the real backends.</summary>
  public void BringChildToFront(IControlPeer child) {
    if (this.Children.Remove(child))
      this.Children.Add(child);
  }

  public event EventHandler<PaintEventArgs>? Paint;
  public event EventHandler<MouseEventArgs>? MouseDown;
  public event EventHandler<MouseEventArgs>? MouseUp;
  public event EventHandler<MouseEventArgs>? MouseMove;
  public event EventHandler<MouseEventArgs>? MouseWheel;
  public event EventHandler? MouseLeave;
  public event EventHandler<KeyEventArgs>? KeyDown;
  public event EventHandler<KeyEventArgs>? KeyUp;
  public event EventHandler<KeyPressEventArgs>? KeyPress;
  public event EventHandler? CaptureLost;

  /// <summary>The platform takes the mouse away mid-press, as another window capturing it would.</summary>
  public void RaiseCaptureLost() => this.CaptureLost?.Invoke(this, EventArgs.Empty);

  /// <summary>How often the control gave the press's capture up (<see cref="Control.Capture"/> set to false).</summary>
  public int CaptureReleases { get; private set; }

  public void ReleaseCapture() => ++this.CaptureReleases;

  /// <summary>Every region passed to <see cref="Invalidate(Rectangle)"/>, in order.</summary>
  public List<Rectangle> InvalidatedRegions { get; } = [];

  public void Invalidate(Rectangle bounds) {
    ++this.InvalidateCount;
    this.InvalidatedRegions.Add(bounds);
  }

  public void InvalidateAll() => ++this.InvalidateCount;
  public void SetFocusable(bool focusable) => this.Focusable = focusable;

  /// <summary>
  /// The visible child peers whose bounds leave this surface's client rectangle — the ones a
  /// backend has to cut off at the edge. A scrolling container moves its children's peers rather
  /// than their logical bounds, so the ones scrolled out of view land here; the real backends must
  /// clip them instead of letting them paint over the container's neighbours.
  /// </summary>
  public List<IControlPeer> ChildrenOutsideClientRectangle {
    get {
      var client = new Rectangle(Point.Empty, this.Bounds.Size);
      var result = new List<IControlPeer>();
      foreach (var child in this.Children)
        if (child is HeadlessPeer peer && peer.Visible && !client.Contains(peer.Bounds))
          result.Add(child);

      return result;
    }
  }

  private PaintEventArgs? _paintArgs;

  // Test helpers — drive the control as the native surface would.

  /// <summary>Raises <see cref="Paint"/> over a fresh recorder whose surface is the control's
  /// client rectangle, so anything drawn past it lands in
  /// <see cref="RecordingGraphics.OutOfBoundsOperations"/> — a real backend's window would clip it
  /// away, and the fake must not pretend otherwise.</summary>
  public RecordingGraphics RaisePaint() => this.RaisePaint(new Rectangle(Point.Empty, this.Bounds.Size));

  /// <summary>Raises <see cref="Paint"/> for an invalidated part of the canvas, as a real peer
  /// passes the region the window system asked to have redrawn.</summary>
  public RecordingGraphics RaisePaint(Rectangle clip) {
    var graphics = new RecordingGraphics { Surface = new Rectangle(Point.Empty, this.Bounds.Size) };
    this.Paint?.Invoke(this, new PaintEventArgs(graphics, clip));
    return graphics;
  }

  /// <summary>Raises <see cref="Paint"/> over a caller-supplied surface, reusing one
  /// <see cref="PaintEventArgs"/> across calls exactly like the real canvas peers — the hook the
  /// steady-state paint-allocation test drives.</summary>
  public void RaisePaint(IGraphics graphics) {
    var args = _paintArgs ??= new PaintEventArgs(graphics, default);
    args.Reset(graphics, new Rectangle(Point.Empty, this.Bounds.Size));
    this.Paint?.Invoke(this, args);
  }

  public void RaiseMouseDown(int x, int y, MouseButtons button = MouseButtons.Left, KeyModifiers modifiers = KeyModifiers.None)
      => this.MouseDown?.Invoke(this, new MouseEventArgs(button, x, y, 0, modifiers));

  /// <summary>The platform's summary of a completed multi-click, as GTK's GDK_2BUTTON_PRESS.</summary>
  public void RaiseMouseDownEcho(int x, int y, int clicks, MouseButtons button = MouseButtons.Left, KeyModifiers modifiers = KeyModifiers.None)
      => this.MouseDown?.Invoke(this, new MouseEventArgs(button, x, y, 0, modifiers, clicks));

  public void RaiseMouseUp(int x, int y, MouseButtons button = MouseButtons.Left, KeyModifiers modifiers = KeyModifiers.None)
      => this.MouseUp?.Invoke(this, new MouseEventArgs(button, x, y, 0, modifiers));

  public void RaiseMouseMove(int x, int y) => this.RaiseMouseMove(new MouseEventArgs(MouseButtons.None, x, y, 0));

  public void RaiseMouseMove(MouseEventArgs move) {
    // Mirrors the real canvas peers, which bridge a move onto the shared pointer channel so a
    // control's MouseMove/MouseEnter surface for owner-drawn surfaces exactly as for native ones.
    this.MouseMove?.Invoke(this, move);
    this.RaisePointerMove(move);
  }

  public void RaiseMouseWheel(int delta, int x = 0, int y = 0, KeyModifiers modifiers = KeyModifiers.None)
      => this.MouseWheel?.Invoke(this, new MouseEventArgs(MouseButtons.None, x, y, delta, modifiers));

  public void RaiseKeyDown(Keys key, KeyModifiers modifiers = KeyModifiers.None)
      => this.KeyDown?.Invoke(this, new KeyEventArgs(key, modifiers));

  public void RaiseKeyUp(Keys key, KeyModifiers modifiers = KeyModifiers.None)
      => this.KeyUp?.Invoke(this, new KeyEventArgs(key, modifiers));

  public void RaiseKeyPress(char c) => this.KeyPress?.Invoke(this, new KeyPressEventArgs(c));

  public void RaiseMouseLeave() {
    this.MouseLeave?.Invoke(this, EventArgs.Empty);
    this.RaisePointerLeave();
  }
}

/// <summary>A popup peer that records every ShowAt/Hide and lets tests trigger light dismissal.</summary>
internal sealed partial class HeadlessPopupPeer : HeadlessCanvasPeer, IPopupPeer {
  /// <summary>The window the surface was created for, so tests can assert that a popup is anchored
  /// to the form that opened it rather than floating unowned.</summary>
  public IWindowPeer? OwnerWindow { get; init; }

  public List<(Point Location, Size Size)> ShowCalls { get; } = [];
  public int HideCount { get; private set; }
  public bool IsShown { get; private set; }

  public bool LightDismiss { get; set; } = true;

  public bool DropShadow { get; set; }

  public bool HostsControls { get; set; }

  /// <summary>Every opacity the core set, in order.</summary>
  public List<double> OpacityCalls { get; } = [];

  public void SetOpacity(double opacity) => this.OpacityCalls.Add(opacity);

  public Func<Point, bool>? OutsidePress { get; set; }
  public Action<Point>? OutsidePointerMove { get; set; }

  /// <summary>How many times the menu engine told this popup a grab handoff to a child is expected.</summary>
  public int ExpectGrabHandoffCount { get; private set; }

  /// <summary>How many times the menu engine had this popup re-take the grab a closed child held.</summary>
  public int RegrabCount { get; private set; }

  /// <summary>The popup this one was anchored to as a nested level, so tests can assert a submenu
  /// chains to the level that opened it rather than to the owning window.</summary>
  public IPopupPeer? ParentPopup { get; private set; }

  /// <summary>Every in-place resize, so a test can assert that a filtered menu re-fits itself.</summary>
  public List<Size> ResizeCalls { get; } = [];

  public void Resize(Size size) => this.ResizeCalls.Add(size);

  public void ExpectGrabHandoff() => ++this.ExpectGrabHandoffCount;
  public void Regrab() => ++this.RegrabCount;
  public void SetParentPopup(IPopupPeer parent) => this.ParentPopup = parent;

  public event EventHandler? Dismissed;

  public void ShowAt(Point screenLocation, Size size) {
    this.ShowCalls.Add((screenLocation, size));
    this.IsShown = true;
  }

  public void Hide() {
    ++this.HideCount;
    this.IsShown = false;
  }

  /// <summary>Dismisses the popup as the platform would: hides the surface first, then raises
  /// <see cref="Dismissed"/>. A no-op while the popup is not shown, matching every real backend.</summary>
  public void FireDismiss() {
    if (!this.IsShown)
      return;

    this.Hide();
    this.Dismissed?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Raises <see cref="Dismissed"/> without hiding — the grab-broken a real backend reports
  /// when a child popup takes the grab from this one. The surface stays shown (the child owns the
  /// grab), so this reproduces the async parent-dismissal that must not tear the cascade down.</summary>
  public void RaiseGrabBroken() => this.Dismissed?.Invoke(this, EventArgs.Empty);

  /// <summary>Simulates a press at a screen point that landed outside this (grab-holding) surface:
  /// offers it to the owner and, only if the owner does not claim it, light-dismisses — exactly what a
  /// real backend does when its capture catches a click beyond the popup.</summary>
  public void FireOutsidePress(Point screen) {
    if (this.OutsidePress?.Invoke(screen) == true)
      return;

    this.FireDismiss();
  }

  /// <summary>Simulates pointer motion at a screen point that the grab redirected here from a shallower
  /// surface — what a real backend reports to the top-level (not the canvas) when the grab-holding popup
  /// catches a move beyond its own bounds.</summary>
  public void FireOutsidePointerMove(Point screen) => this.OutsidePointerMove?.Invoke(screen);
}

/// <summary>
/// An <see cref="IGraphics"/> that records draw calls for assertions and measures text
/// deterministically.
///
/// It models the clip region for real rather than just logging the push/pop: every draw is
/// intersected with the current clip, so a control that paints outside its client rectangle is
/// detectable instead of silently recorded. <see cref="Operations"/> keeps listing what the control
/// asked for (assertions about intent keep working), while <see cref="ClippedOperations"/> lists
/// only what would actually reach the surface and <see cref="OutOfBoundsOperations"/> lists the ops
/// that fell wholly or partly outside — the assertion hook for "a control's paint is clipped to its
/// client rectangle".
/// </summary>
internal sealed partial class RecordingGraphics : IGraphics {
  private const int _CharWidth = 7;
  private const int _LineHeight = 16;

  private readonly Stack<Rectangle> _clips = new();

  /// <summary>Every draw call the control issued, clipped or not — the record of intent.</summary>
  public List<string> Operations { get; } = [];

  /// <summary>
  /// Whether <see cref="DrawThemePart"/> accepts parts (recording them as <c>part …</c>) the way a
  /// backend with a platform renderer does; off by default, which plays a backend without one.
  /// </summary>
  public bool AcceptsThemeParts { get; init; }

  public bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds) {
    if (!this.AcceptsThemeParts)
      return false;

    this.Record($"part {part} {state} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}", bounds);
    return true;
  }

  /// <summary>Every image handed to <see cref="DrawImage(IImage, Rectangle)"/>, so a test can see which one it was.</summary>
  /// <remarks>
  /// The operation log records only a size, and an animated image is the same size as its frames —
  /// so nothing in it can tell a drawable frame from the wrapper around one.
  /// </remarks>
  public List<IImage> DrawnImages { get; } = [];

  /// <summary>Only the draws that survive the current clip region, in order.</summary>
  public List<string> ClippedOperations { get; } = [];

  /// <summary>Every draw whose bounds left the clip region, as <c>op | bounds</c>.</summary>
  public List<string> OutOfBoundsOperations { get; } = [];

  /// <summary>Every text draw with the font it used, so tests can assert font adoption.</summary>
  public List<(string Text, Font Font)> TextDraws { get; } = [];

  /// <summary>The rectangle each text draw was laid out in, so a test can assert that a glyph in the
  /// trailing corner of a header was actually reserved space rather than painted over the caption.</summary>
  public List<(string Text, Rectangle Bounds)> TextRects { get; } = [];

  /// <summary>
  /// The clip the surface starts with — the control's client rectangle. Unbounded by default so
  /// the many tests that only assert draw calls stay unaffected; the canvas peer sets it to the
  /// control's size when it raises a paint.
  /// </summary>
  public Rectangle Surface { get; set; } = new(int.MinValue / 2, int.MinValue / 2, int.MaxValue, int.MaxValue);

  /// <summary>The clip currently in force: the surface intersected with every pushed rectangle.</summary>
  public Rectangle CurrentClip => _clips.Count > 0 ? _clips.Peek() : this.Surface;

  /// <summary>Whether every draw so far stayed inside the clip region.</summary>
  public bool StayedInBounds => this.OutOfBoundsOperations.Count == 0;

  private RecordingGraphics RecordStroke(int thickness) {
    this.StrokeWidths.Add(thickness);
    return this;
  }

  private void Record(string op, Rectangle bounds) {
    this.Operations.Add(op);

    var clip = this.CurrentClip;
    if (!clip.IntersectsWith(bounds)) {
      this.OutOfBoundsOperations.Add($"{op} | {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}");
      return;
    }

    if (!clip.Contains(bounds))
      this.OutOfBoundsOperations.Add($"{op} | {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}");

    this.ClippedOperations.Add(op);
  }

  public void FillRectangle(Color color, Rectangle bounds)
      => this.Record($"fill {Hex(color)} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}", bounds);

  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1)
      => this.RecordStroke(thickness).Record($"rect {Hex(color)} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}", bounds);

  public void FillEllipse(Color color, Rectangle bounds)
      => this.Record($"fillellipse {Hex(color)} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}", bounds);

  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1)
      => this.RecordStroke(thickness).Record($"ellipse {Hex(color)} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}", bounds);

  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius)
      => this.Record($"fillround {Hex(color)} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height} r{radius}", bounds);

  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1)
      => this.Record($"round {Hex(color)} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height} r{radius}", bounds);

  /// <summary>The thickness of every solid line, rectangle and ellipse outline, in order; the operation log leaves it out.</summary>
  public List<int> StrokeWidths { get; } = [];

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1)
      => this.RecordStroke(thickness).Record(
          $"line {Hex(color)} {x1},{y1}-{x2},{y2}",
          Rectangle.FromLTRB(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2) + 1, Math.Max(y1, y2) + 1));

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle) {
    if (dashStyle == DashStyle.Solid) {
      this.DrawLine(color, x1, y1, x2, y2, thickness);
      return;
    }

    ReadOnlySpan<Point> ends = [new(x1, y1), new(x2, y2)];
    this.RecordPath("line", color, ends, thickness, dashStyle);
  }

  public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => this.RecordPath("polyline", color, points, thickness, dashStyle);

  public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => this.RecordPath("polygon", color, points, thickness, dashStyle);

  public void FillPolygon(Color color, ReadOnlySpan<Point> points)
      => this.RecordPath("fillpolygon", color, points, 0, DashStyle.Solid);

  /// <summary>Records a path as <c>fillpath #color x,y … | x,y … {mode}</c>, one group of points per figure.</summary>
  public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    if (points.IsEmpty)
      return;

    var text = new System.Text.StringBuilder($"fillpath {Hex(color)}");
    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
    int index = 0, figure = 0, inFigure = 0;
    foreach (var p in points) {
      if (inFigure == 0 && index > 0)
        text.Append(" |");
      text.Append($" {p.X},{p.Y}");
      left = Math.Min(left, p.X);
      top = Math.Min(top, p.Y);
      right = Math.Max(right, p.X);
      bottom = Math.Max(bottom, p.Y);
      ++index;
      if (++inFigure >= (figure < figureLengths.Length ? figureLengths[figure] : int.MaxValue)) {
        inFigure = 0;
        ++figure;
      }
    }

    text.Append($" {fillMode}");
    this.Record(text.ToString(), Rectangle.FromLTRB(left, top, right + 1, bottom + 1));
  }

  /// <summary>Every pattern a path was filled with, copied, in order.</summary>
  public List<(int[] Argb, int Width, int Height, System.Numerics.Matrix3x2 Transform, PatternWrap Wrap)> FilledPatterns { get; } = [];

  /// <summary>
  /// Records a pattern fill as <c>fillpattern WxH wrap m11,m12,m21,m22,dx,dy x,y … | x,y … {mode}</c> and keeps
  /// a copy of the pattern in <see cref="FilledPatterns"/>.
  /// </summary>
  public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    if (points.IsEmpty)
      return;

    var m = pattern.Transform;
    this.FilledPatterns.Add((pattern.Argb[..(pattern.Width * pattern.Height)].ToArray(), pattern.Width, pattern.Height, m, pattern.Wrap));
    var text = new System.Text.StringBuilder($"fillpattern {pattern.Width}x{pattern.Height} {pattern.Wrap} {Matrix(m)}");
    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
    int index = 0, figure = 0, inFigure = 0;
    foreach (var p in points) {
      if (inFigure == 0 && index > 0)
        text.Append(" |");
      text.Append($" {p.X},{p.Y}");
      left = Math.Min(left, p.X);
      top = Math.Min(top, p.Y);
      right = Math.Max(right, p.X);
      bottom = Math.Max(bottom, p.Y);
      ++index;
      if (++inFigure >= (figure < figureLengths.Length ? figureLengths[figure] : int.MaxValue)) {
        inFigure = 0;
        ++figure;
      }
    }

    text.Append($" {fillMode}");
    this.Record(text.ToString(), Rectangle.FromLTRB(left, top, right + 1, bottom + 1));
  }

  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    ReadOnlySpan<Point> points = [start, control1, control2, end];
    this.RecordPath("bezier", color, points, thickness, dashStyle);
  }

  /// <summary>
  /// Records a path as <c>kind #color x,y x,y … [t{thickness}] [dash]</c> (the thickness for strokes,
  /// the dash style when not solid), bounded by its points' box.
  /// </summary>
  private void RecordPath(string kind, Color color, ReadOnlySpan<Point> points, int thickness, DashStyle dashStyle) {
    if (points.IsEmpty)
      return;

    var text = new System.Text.StringBuilder($"{kind} {Hex(color)}");
    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
    foreach (var p in points) {
      text.Append($" {p.X},{p.Y}");
      left = Math.Min(left, p.X);
      top = Math.Min(top, p.Y);
      right = Math.Max(right, p.X);
      bottom = Math.Max(bottom, p.Y);
    }

    if (thickness > 0)
      text.Append($" t{thickness}");
    if (dashStyle != DashStyle.Solid)
      text.Append($" {dashStyle}");

    this.Record(text.ToString(), Rectangle.FromLTRB(left, top, right + 1, bottom + 1));
  }

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) {
    this.Record($"text \"{text}\" {Hex(color)} {alignment} @{bounds.X},{bounds.Y}", bounds);
    this.TextDraws.Add((text, font));
    this.TextRects.Add((text, bounds));
  }

  /// <summary>Records <c>text "…" #color alignment @x,y m11,m12,m21,m22,dx,dy</c>, over the box the transform maps the bounds to.</summary>
  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, System.Numerics.Matrix3x2 transform) {
    this.Record($"text \"{text}\" {Hex(color)} {alignment} @{bounds.X},{bounds.Y} {Matrix(transform)}", Transforms.Bounds(bounds, transform));
    this.TextDraws.Add((text, font));
    this.TextRects.Add((text, bounds));
  }

  public void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise) {
    this.Record($"vtext \"{text}\" {Hex(color)} {(clockwise ? "cw" : "ccw")} @{bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}", bounds);
    this.TextDraws.Add((text, font));
    this.TextRects.Add((text, bounds));
  }

  /// <summary>Records <c>image WxH @x,y,w,h m11,m12,m21,m22,dx,dy</c>.</summary>
  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, System.Numerics.Matrix3x2 transform) {
    this.DrawnScalings.Add(scaling);
    this.DrawnImages.Add(image);
    this.Record($"image {image.Width}x{image.Height} @{bounds.X},{bounds.Y},{bounds.Width},{bounds.Height} {Matrix(transform)}", Transforms.Bounds(bounds, transform));
  }

  /// <summary>The six elements to three decimals, a negative zero written as 0.</summary>
  internal static string Matrix(System.Numerics.Matrix3x2 m)
      => System.FormattableString.Invariant($"{N(m.M11)},{N(m.M12)},{N(m.M21)},{N(m.M22)},{N(m.M31)},{N(m.M32)}");

  private static float N(float value) => MathF.Round(value, 3) + 0f;

  /// <summary>When set, <see cref="MeasureText"/> scales its answer by the font's size over this size in
  /// points, as a real graphics' text grows with the font. Unset by default.</summary>
  public float? FontScaleBase { get; init; }

  public Size MeasureText(string text, Font font) {
    var size = Measure(text);
    if (this.FontScaleBase is not { } fontBase || fontBase <= 0)
      return size;

    var factor = font.SizeInPoints / fontBase;
    return new((int)Math.Round(size.Width * factor), (int)Math.Round(size.Height * factor));
  }

  /// <summary>The deterministic measurement shared with <see cref="HeadlessBackend.MeasureText"/>.</summary>
  internal static Size Measure(string text) => new((text?.Length ?? 0) * _CharWidth, _LineHeight);

  public void DrawImage(IImage image, Rectangle bounds) {
    this.DrawnImages.Add(image);
    this.Record($"image {image.Width}x{image.Height} @{bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}", bounds);
  }

  /// <summary>Every <see cref="ImageScaling"/> an image was drawn with, in order; the two-argument overload records none.</summary>
  public List<ImageScaling> DrawnScalings { get; } = [];

  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) {
    this.DrawnScalings.Add(scaling);
    this.DrawImage(image, bounds);
  }

  public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling) {
    this.DrawnScalings.Add(scaling);
    this.DrawnImages.Add(image);
    this.Record($"imagemirror {image.Width}x{image.Height} @{bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}", bounds);
  }

  /// <summary>The device scale this fake surface reports; 1 unless a test models a HiDPI surface.</summary>
  public double DeviceScale { get; set; } = 1;

  public void PushClip(Rectangle bounds) {
    this.Operations.Add($"clip {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}");

    // A push narrows the region; it can never widen it, exactly like cairo_clip and GDI's
    // IntersectClipRect.
    var clip = this.CurrentClip;
    clip.Intersect(bounds);
    _clips.Push(clip);
  }

  /// <summary>
  /// Records a path clip as <c>clippath x,y … | x,y … {mode}</c>; for <see cref="CurrentClip"/> it narrows the
  /// region to the path's bounding box.
  /// </summary>
  public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    var text = new System.Text.StringBuilder("clippath");
    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
    int index = 0, figure = 0, inFigure = 0;
    foreach (var p in points) {
      if (inFigure == 0 && index > 0)
        text.Append(" |");
      text.Append($" {p.X},{p.Y}");
      left = Math.Min(left, p.X);
      top = Math.Min(top, p.Y);
      right = Math.Max(right, p.X);
      bottom = Math.Max(bottom, p.Y);
      ++index;
      if (++inFigure >= (figure < figureLengths.Length ? figureLengths[figure] : int.MaxValue)) {
        inFigure = 0;
        ++figure;
      }
    }

    text.Append($" {fillMode}");
    this.Operations.Add(text.ToString());
    var clip = this.CurrentClip;
    clip.Intersect(points.IsEmpty ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right, bottom));
    _clips.Push(clip);
  }

  public void PopClip() {
    this.Operations.Add("unclip");
    if (_clips.Count > 0)
      _clips.Pop();
  }

  /// <summary>Whether any recorded draw-text op contains the given substring.</summary>
  public bool DrewText(string substring) => this.Operations.Exists(o => o.StartsWith("text ") && o.Contains(substring));

  /// <summary>Whether text containing the given substring survived the clip region.</summary>
  public bool DrewTextClipped(string substring)
      => this.ClippedOperations.Exists(o => o.StartsWith("text ") && o.Contains(substring));

  /// <summary>Whether any text containing the given substring was drawn in the given font.</summary>
  public bool DrewTextWithFont(string substring, Font font)
      => this.TextDraws.Exists(d => d.Text.Contains(substring) && d.Font == font);

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
}


/// <summary>A stand-in for a real platform check box, so the promoted path is testable headlessly.</summary>
internal sealed class HeadlessCheckBoxPeer : HeadlessPeer, ICheckBoxPeer, ISpaceClickPeer {
  void ISpaceClickPeer.ClickOnSpaceRelease() => this.RaiseUserToggle();

  private CheckState _state;

  public event EventHandler? CheckedChanged;

  public void SetChecked(bool value) => this.SetCheckState(value ? CheckState.Checked : CheckState.Unchecked);

  public bool GetChecked() => _state is not CheckState.Unchecked;

  public void SetCheckState(CheckState value) => _state = value;

  public CheckState GetCheckState() => _state;

  /// <summary>Whether the widget has been told to offer the third state.</summary>
  public bool ThreeState { get; private set; }

  public void SetThreeState(bool value) => this.ThreeState = value;

  /// <summary>
  /// Simulates the user working the widget itself, modelling a platform that runs the cycle on its own
  /// (Win32's <c>BS_AUTO3STATE</c>, AppKit's mixed state) — the widget reaches the next state and then
  /// reports, which is the order the core has to survive.
  /// </summary>
  public void RaiseUserToggle() {
    _state = _state switch {
      CheckState.Unchecked => CheckState.Checked,
      CheckState.Checked when this.ThreeState => CheckState.Indeterminate,
      _ => CheckState.Unchecked,
    };

    CheckedChanged?.Invoke(this, EventArgs.Empty);
  }
}


/// <summary>
/// A stand-in for a real platform radio button. Models the GTK widget, which has already switched itself
/// on by the time it reports; the core ignores the reported state and runs its own click path either way.
/// </summary>
internal sealed partial class HeadlessRadioButtonPeer : HeadlessPeer, IRadioButtonPeer, ISpaceClickPeer {
  void ISpaceClickPeer.ClickOnSpaceRelease() => this.RaiseUserSelect();

  private bool _checked;

  public event EventHandler? CheckedChanged;

  public void SetChecked(bool value) => _checked = value;

  public bool GetChecked() => _checked;

  /// <summary>Simulates the user selecting the widget itself.</summary>
  public void RaiseUserSelect() {
    _checked = true;
    CheckedChanged?.Invoke(this, EventArgs.Empty);
  }
}


/// <summary>A stand-in for a real platform caption frame, so the promoted path is testable headlessly.</summary>
internal sealed partial class HeadlessGroupBoxPeer : HeadlessPeer, IGroupBoxPeer {
  /// <summary>The child peers this frame is hosting, in the order they arrived.</summary>
  public List<IControlPeer> Children { get; } = [];

  /// <summary>Where the frame's top line was last put.</summary>
  public int FrameTop { get; private set; }

  public void SetFrameTop(int pixels) => this.FrameTop = pixels;

  public bool DrawsFrame { get; set; } = true;

  public void AddChild(IControlPeer child) => this.Children.Add(child);

  public void RemoveChild(IControlPeer child) => this.Children.Remove(child);
}


/// <summary>A stand-in for a real platform list, so the promoted path is testable headlessly.</summary>
internal sealed partial class HeadlessListBoxPeer : HeadlessPeer, IListBoxPeer {
  /// <summary>The row height the fake lays its rows out at, so the geometry readers have an answer.</summary>
  private const int _RowHeight = 20;

  private int _selectedIndex = -1;

  public event EventHandler? SelectionChanged;

  public event EventHandler? ItemActivated;

  /// <summary>The item texts the core last handed over.</summary>
  public string[] Items { get; private set; } = [];

  /// <summary>The index the widget was last told to scroll to.</summary>
  public int ScrolledTo { get; private set; } = -1;

  /// <summary>The first visible row, as a real widget would report it.</summary>
  public int TopIndex { get; set; }

  public void SetItems(ReadOnlySpan<string> items, int selectedIndex) {
    this.Items = items.ToArray();
    _selectedIndex = selectedIndex;
  }

  public void SetSelectedIndex(int index) => _selectedIndex = index;

  public int GetSelectedIndex() => _selectedIndex;

  public void ScrollIntoView(int index) {
    this.ScrolledTo = index;
    this.TopIndex = index;
  }

  public int GetTopIndex() => this.TopIndex;

  public int IndexFromPoint(int x, int y) {
    var index = this.TopIndex + (y / _RowHeight);
    return index >= 0 && index < this.Items.Length ? index : -1;
  }

  /// <summary>Simulates the user picking a row.</summary>
  public void RaiseUserSelect(int index) {
    _selectedIndex = index;
    SelectionChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Simulates the user activating a row by double click or Enter.</summary>
  public void RaiseUserActivate() => ItemActivated?.Invoke(this, EventArgs.Empty);
}


/// <summary>A stand-in for a real platform drop-down list, so the promoted path is testable headlessly.</summary>
internal sealed partial class HeadlessComboBoxPeer : HeadlessPeer, IComboBoxPeer {
  private int _selectedIndex = -1;

  public event EventHandler? SelectionChanged;

  public event EventHandler? DropDownOpened;

  public event EventHandler? DropDownClosed;

  /// <summary>The item texts the core last handed over.</summary>
  public string[] Items { get; private set; } = [];

  /// <summary>Whether the widget's own list is open.</summary>
  public bool DroppedDown { get; private set; }

  public void SetItems(ReadOnlySpan<string> items, int selectedIndex) {
    this.Items = items.ToArray();
    _selectedIndex = selectedIndex;
  }

  public void SetSelectedIndex(int index) => _selectedIndex = index;

  public int GetSelectedIndex() => _selectedIndex;

  /// <summary>Models a real widget, which reports the edge it just went through.</summary>
  public void SetDroppedDown(bool droppedDown) {
    if (this.DroppedDown == droppedDown)
      return;

    this.DroppedDown = droppedDown;
    if (droppedDown)
      DropDownOpened?.Invoke(this, EventArgs.Empty);
    else
      DropDownClosed?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Simulates the user picking a row.</summary>
  public void RaiseUserSelect(int index) {
    _selectedIndex = index;
    SelectionChanged?.Invoke(this, EventArgs.Empty);
  }
}


/// <summary>A stand-in for a real platform scroll bar, so the promoted path is testable headlessly.</summary>
internal sealed partial class HeadlessScrollBarPeer : HeadlessPeer, IScrollBarPeer {
  private int _value;

  public event EventHandler<ScrollEventType>? Scrolled;

  /// <summary>Whether the backend was asked for a vertical bar.</summary>
  public bool Vertical { get; init; }

  public int Minimum { get; private set; }

  public int Maximum { get; private set; }

  public int LargeChange { get; private set; }

  public int SmallChange { get; private set; }

  /// <summary>How often the core pushed the range — each push redraws a real bar.</summary>
  public int RangePushes { get; private set; }

  public void SetRange(int minimum, int maximum, int largeChange, int smallChange) {
    ++this.RangePushes;
    this.Minimum = minimum;
    this.Maximum = maximum;
    this.LargeChange = largeChange;
    this.SmallChange = smallChange;
  }

  public void SetValue(int value) => _value = value;

  public int GetValue() => _value;

  /// <summary>Simulates the user scrolling the widget to a position with the given gesture.</summary>
  public void RaiseUserScroll(int value, ScrollEventType type) {
    _value = value;
    Scrolled?.Invoke(this, type);
  }

  /// <summary>Simulates the widget reporting the end of a gesture, which moves nothing.</summary>
  public void RaiseEndScroll() => Scrolled?.Invoke(this, ScrollEventType.EndScroll);
}


/// <summary>A stand-in for a real platform hyperlink, so the promoted path is testable headlessly.</summary>
internal sealed partial class HeadlessLinkLabelPeer : HeadlessPeer, ILinkLabelPeer {
  public event EventHandler? LinkActivated;

  public bool Visited { get; private set; }

  public void SetVisited(bool visited) => this.Visited = visited;

  /// <summary>Simulates the user activating the link.</summary>
  public void RaiseUserActivate() => LinkActivated?.Invoke(this, EventArgs.Empty);
}


/// <summary>A stand-in for a real platform progress indicator, so the promoted path is testable.</summary>
internal sealed class HeadlessProgressBarPeer : HeadlessPeer, IProgressBarPeer, IRightToLeftLayoutPeer {
  public double Fraction { get; private set; }

  /// <summary>Whether the control asked the widget to mirror its layout.</summary>
  public bool RightToLeftLayout { get; private set; }

  public void SetRightToLeftLayout(bool mirrored) => this.RightToLeftLayout = mirrored;

  public bool Marquee { get; private set; }

  public int Pulses { get; private set; }

  public void SetFraction(double fraction) => this.Fraction = fraction;

  public void SetMarquee(bool marquee) => this.Marquee = marquee;

  public void Pulse() => ++this.Pulses;
}


/// <summary>A stand-in for a real platform slider, so the promoted path is testable headlessly.</summary>
internal sealed class HeadlessTrackBarPeer : HeadlessPeer, ITrackBarPeer, IRightToLeftLayoutPeer {
  private int _value;

  /// <summary>Whether the control asked the widget to mirror its layout.</summary>
  public bool RightToLeftLayout { get; private set; }

  public void SetRightToLeftLayout(bool mirrored) => this.RightToLeftLayout = mirrored;

  public event EventHandler? ValueChanged;

  public bool Vertical { get; init; }

  public int Minimum { get; private set; }

  public int Maximum { get; private set; }

  public int SmallChange { get; private set; }

  public int LargeChange { get; private set; }

  public void SetRange(int minimum, int maximum) => (this.Minimum, this.Maximum) = (minimum, maximum);

  public void SetValue(int value) => _value = value;

  public int GetValue() => _value;

  public void SetSteps(int smallChange, int largeChange) => (this.SmallChange, this.LargeChange) = (smallChange, largeChange);

  /// <summary>Simulates the user dragging the slider to a position.</summary>
  public void RaiseUserDrag(int value) {
    _value = value;
    ValueChanged?.Invoke(this, EventArgs.Empty);
  }
}


/// <summary>
/// A stand-in for a browser engine: it records what the core asked for and, on demand, plays a navigation
/// through the same Navigating → Navigated sequence a real engine does, with a simple history.
/// </summary>
internal sealed partial class HeadlessWebViewPeer : HeadlessPeer, IWebViewPeer {
  private readonly List<string> _history = [];
  private int _current = -1;

  public event EventHandler<WebViewNavigatingEventArgs>? Navigating;
  public event EventHandler<WebViewNavigatedEventArgs>? Navigated;
  public event EventHandler<WebViewNavigationFailedEventArgs>? NavigationFailed;
  public event EventHandler? DocumentTitleChanged;
  public event EventHandler<WebViewNewWindowEventArgs>? NewWindowRequested;
  public event EventHandler<WebViewProgressChangedEventArgs>? ProgressChanged;
  public event EventHandler<WebViewDownloadStartingEventArgs>? DownloadStarting;
  public event EventHandler<WebViewMessageReceivedEventArgs>? MessageReceived;

  /// <summary>How many times the core opened the message channel.</summary>
  public int EnableMessagesCalls { get; private set; }

  public void EnableMessages() => ++this.EnableMessagesCalls;

  /// <summary>Plays the page posting <paramref name="message"/> to the host.</summary>
  public void SimulateMessage(string message) => this.MessageReceived?.Invoke(this, new(message));

  /// <summary>Every document script the core set, in order; <see langword="null"/> where it removed it.</summary>
  public List<string?> DocumentScripts { get; } = [];

  public int StopCalls { get; private set; }

  public void Stop() => ++this.StopCalls;

  public void SetDocumentScript(string? script) => this.DocumentScripts.Add(script);

  /// <summary>Plays the page asking for a new window.</summary>
  public void SimulateNewWindow(string url) => this.NewWindowRequested?.Invoke(this, new(url));

  /// <summary>Plays a load's progress.</summary>
  public void SimulateProgress(long current, long maximum = 100) => this.ProgressChanged?.Invoke(this, new(current, maximum));

  /// <summary>Plays a download about to start; returns whether it goes ahead.</summary>
  public bool SimulateDownload(string url, string fileName = "") {
    var args = new WebViewDownloadStartingEventArgs(url, fileName);
    this.DownloadStarting?.Invoke(this, args);
    return !args.Cancel;
  }

  /// <summary>Every address the core asked the engine to load, in order.</summary>
  public List<string> Requested { get; } = [];

  /// <summary>Every HTML string the core asked the engine to show, in order.</summary>
  public List<string> RequestedHtml { get; } = [];

  /// <summary>Every navigation the core told the engine to cancel.</summary>
  public List<string> Cancelled { get; } = [];

  public int GoBackCalls { get; private set; }
  public int GoForwardCalls { get; private set; }
  public int ReloadCalls { get; private set; }

  /// <summary>When set, a requested navigation completes at once, as a fast engine's would.</summary>
  public bool CompleteImmediately { get; set; }

  public string DocumentTitle { get; private set; } = string.Empty;

  public bool CanGoBack => _current > 0;

  public bool CanGoForward => _current >= 0 && _current < _history.Count - 1;

  public void Navigate(string url) {
    this.Requested.Add(url);
    if (this.CompleteImmediately)
      this.SimulateNavigation(url);
  }

  public void NavigateToString(string html) => this.RequestedHtml.Add(html);

  /// <summary>Every request navigation the core asked for, in order: the address, the body and the headers.</summary>
  public List<(string Url, byte[]? PostData, string? Headers)> RequestedWith { get; } = [];

  public void Navigate(string url, byte[]? postData, string? headers) {
    this.RequestedWith.Add((url, postData, headers));
    this.Navigate(url);
  }

  public void GoBack() {
    ++this.GoBackCalls;
    if (this.CanGoBack)
      this.Navigated?.Invoke(this, new(_history[--_current]));
  }

  public void GoForward() {
    ++this.GoForwardCalls;
    if (this.CanGoForward)
      this.Navigated?.Invoke(this, new(_history[++_current]));
  }

  public void Reload() => ++this.ReloadCalls;

  public int PrintCalls { get; private set; }

  public void Print() => ++this.PrintCalls;

  /// <summary>Every zoom factor the core set, in order.</summary>
  public List<double> ZoomFactors { get; } = [];

  public void SetZoomFactor(double factor) => this.ZoomFactors.Add(factor);

  /// <summary>Every script the core asked to run, in order, with the callback that answers it.</summary>
  public List<(string Script, Action<string?, Exception?> Completed)> Scripts { get; } = [];

  /// <summary>When set, a script is answered at once with this JSON, as a fast engine would.</summary>
  public string? ImmediateScriptResult { get; set; }

  /// <summary>When set, answers a script at once with what it returns, unless that is <see langword="null"/>.</summary>
  public Func<string, string?>? ScriptResponder { get; set; }

  public void ExecuteScript(string script, Action<string?, Exception?> completed) {
    this.Scripts.Add((script, completed));
    if (this.ScriptResponder?.Invoke(script) is { } answer)
      completed(answer, null);
    else if (this.ImmediateScriptResult is { } json)
      completed(json, null);
  }

  /// <summary>Answers the script at <paramref name="index"/> with a JSON result.</summary>
  public void CompleteScript(int index, string? json) => this.Scripts[index].Completed(json, null);

  /// <summary>Answers the script at <paramref name="index"/> with a failure.</summary>
  public void FailScript(int index, Exception error) => this.Scripts[index].Completed(null, error);

  /// <summary>Plays one top-level navigation: Navigating first, then — unless the core cancelled it — the
  /// history entry and Navigated. Returns whether it went ahead.</summary>
  public bool SimulateNavigation(string url, string targetFrameName = "") {
    var args = new WebViewNavigatingEventArgs(url, targetFrameName);
    this.Navigating?.Invoke(this, args);
    if (args.Cancel) {
      this.Cancelled.Add(url);
      return false;
    }

    _history.RemoveRange(_current + 1, _history.Count - _current - 1);
    _history.Add(url);
    _current = _history.Count - 1;
    this.Navigated?.Invoke(this, new(url));
    return true;
  }

  /// <summary>Plays only the start of a navigation — the main frame's, a redirect's or a sub-frame's — and returns whether the core let it go ahead.</summary>
  public bool SimulateNavigating(string url, string targetFrameName = "") {
    var args = new WebViewNavigatingEventArgs(url, targetFrameName);
    this.Navigating?.Invoke(this, args);
    if (args.Cancel)
      this.Cancelled.Add(url);

    return !args.Cancel;
  }

  /// <summary>Plays a failed navigation.</summary>
  public void SimulateFailure(string url, WebViewError error, int status = 0)
      => this.NavigationFailed?.Invoke(this, new(url, error, status));

  /// <summary>Plays the loaded document changing its title.</summary>
  public void SimulateTitle(string title) {
    this.DocumentTitle = title;
    this.DocumentTitleChanged?.Invoke(this, EventArgs.Empty);
  }
}
