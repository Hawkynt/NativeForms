using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>The button set a message box offers. The numeric values match <c>System.Windows.Forms.MessageBoxButtons</c> and the Win32 <c>MB_*</c> flags.</summary>
public enum MessageBoxButtons {
  /// <summary>An OK button only.</summary>
  OK = 0,

  /// <summary>OK and Cancel.</summary>
  OKCancel = 1,

  /// <summary>Abort, Retry and Ignore.</summary>
  AbortRetryIgnore = 2,

  /// <summary>Yes, No and Cancel.</summary>
  YesNoCancel = 3,

  /// <summary>Yes and No.</summary>
  YesNo = 4,

  /// <summary>Retry and Cancel.</summary>
  RetryCancel = 5,

  /// <summary>Cancel, Try Again and Continue.</summary>
  CancelTryContinue = 6,
}

/// <summary>The severity glyph a message box shows. The numeric values match <c>System.Windows.Forms.MessageBoxIcon</c> and the Win32 <c>MB_ICON*</c> flags.</summary>
public enum MessageBoxIcon {
  /// <summary>No icon.</summary>
  None = 0,

  /// <summary>A red error symbol.</summary>
  Error = 0x10,

  /// <summary>A question mark.</summary>
  Question = 0x20,

  /// <summary>A yellow warning symbol.</summary>
  Warning = 0x30,

  /// <summary>A blue information symbol.</summary>
  Information = 0x40,

  /// <summary>The error symbol under its Win32 name (<c>MB_ICONHAND</c>).</summary>
  Hand = Error,

  /// <summary>The error symbol under its Win32 name (<c>MB_ICONSTOP</c>).</summary>
  Stop = Error,

  /// <summary>The warning symbol under its Win32 name (<c>MB_ICONEXCLAMATION</c>).</summary>
  Exclamation = Warning,

  /// <summary>The information symbol under its Win32 name (<c>MB_ICONASTERISK</c>).</summary>
  Asterisk = Information,
}

/// <summary>Which button of a message box starts with the focus, so Enter presses it. The numeric values match <c>System.Windows.Forms.MessageBoxDefaultButton</c> and the Win32 <c>MB_DEFBUTTON*</c> flags.</summary>
public enum MessageBoxDefaultButton {
  /// <summary>The first button.</summary>
  Button1 = 0,

  /// <summary>The second button.</summary>
  Button2 = 0x100,

  /// <summary>The third button.</summary>
  Button3 = 0x200,

  /// <summary>The fourth button (the Help button, where one is shown).</summary>
  Button4 = 0x300,
}

/// <summary>How a message box is placed and laid out. The numeric values match <c>System.Windows.Forms.MessageBoxOptions</c> and the Win32 <c>MB_*</c> flags.</summary>
[Flags]
public enum MessageBoxOptions {
  /// <summary>No option.</summary>
  None = 0,

  /// <summary>Shown on the default desktop, even when the application runs on another (Windows only).</summary>
  DefaultDesktopOnly = 0x20000,

  /// <summary>The text is right-aligned.</summary>
  RightAlign = 0x80000,

  /// <summary>Text and buttons read right to left.</summary>
  RtlReading = 0x100000,

  /// <summary>Shown on the active desktop, for a service (Windows only).</summary>
  ServiceNotification = 0x200000,
}

/// <summary>
/// Shows the platform's native message box — <c>MessageBoxW</c> on Windows, a <c>GtkMessageDialog</c>
/// on Linux — and reports which button the user pressed. Runs application-modal on the calling
/// (UI) thread, so it must be invoked from inside <see cref="Application.Run(Form)"/>.
/// </summary>
public static class MessageBox {
  /// <summary>
  /// Whether the standard-button overloads show the toolkit's themed, owner-drawn box instead of the
  /// platform's. <see langword="null"/> (the default) decides by the theme: the owner-drawn box under a
  /// dark theme, which the platform box would ignore, and the platform box otherwise (and always in
  /// high contrast, which the platform honours best). <see langword="true"/>/<see langword="false"/>
  /// force the choice.
  /// </summary>
  public static bool? UseOwnerDrawn { get; set; }

  /// <summary>
  /// Supplies the caption of each standard button (<see cref="DialogResult.OK"/>, <c>Cancel</c>,
  /// <c>Yes</c>, <c>No</c>, <c>Abort</c>, <c>Retry</c>, <c>Ignore</c>, <c>TryAgain</c>, <c>Continue</c>, and
  /// <see cref="DialogResult.None"/> for the Help button) in the owner-drawn box, for
  /// localisation; an <c>&amp;</c> marks its mnemonic. <see langword="null"/>, or a null or empty answer,
  /// keeps the English caption. The platform box always uses the platform's own captions.
  /// </summary>
  public static Func<DialogResult, string>? ButtonCaptions { get; set; }

  /// <summary>Shows <paramref name="text"/> with an OK button and no caption or icon.</summary>
  public static DialogResult Show(string text)
      => Show(text, string.Empty);

  /// <summary>Shows <paramref name="text"/> under <paramref name="caption"/> with an OK button.</summary>
  public static DialogResult Show(string text, string caption)
      => Show(text, caption, MessageBoxButtons.OK);

  /// <summary>Shows <paramref name="text"/> under <paramref name="caption"/> with the given button set.</summary>
  public static DialogResult Show(string text, string caption, MessageBoxButtons buttons)
      => Show(text, caption, buttons, MessageBoxIcon.None);

  /// <summary>Shows <paramref name="text"/> under <paramref name="caption"/> with the given buttons and icon.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
      => Show(RequireBackend(), null, text, caption, buttons, icon);

  /// <summary>Shows <paramref name="text"/> owned by <paramref name="owner"/> with an OK button and no caption or icon.</summary>
  public static DialogResult Show(IWin32Window owner, string text)
      => Show(owner, text, string.Empty);

  /// <summary>Shows <paramref name="text"/> owned by <paramref name="owner"/> under <paramref name="caption"/> with an OK button.</summary>
  public static DialogResult Show(IWin32Window owner, string text, string caption)
      => Show(owner, text, caption, MessageBoxButtons.OK);

  /// <summary>Shows <paramref name="text"/> owned by <paramref name="owner"/> under <paramref name="caption"/> with the given button set.</summary>
  public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons)
      => Show(owner, text, caption, buttons, MessageBoxIcon.None);

  /// <summary>
  /// Shows <paramref name="text"/> owned by (transient to) <paramref name="owner"/> under
  /// <paramref name="caption"/> with the given buttons and icon. The owner must be realized; an
  /// unrealized owner falls back to the running application backend without ownership.
  /// </summary>
  /// <exception cref="InvalidOperationException">The owner is unrealized and no application message loop is running.</exception>
  public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
      => Show(owner.OwnerForm()?.Backend ?? RequireBackend(), owner.OwnerForm(), text, caption, buttons, icon);

  /// <summary>Shows <paramref name="text"/> with the given buttons and icon, <paramref name="defaultButton"/> focused.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
      => Show(RequireBackend(), null, text, caption, buttons, icon, defaultButton, MessageBoxOptions.None);

  /// <summary>Shows <paramref name="text"/> with the given buttons, icon, focused button and <paramref name="options"/>.</summary>
  /// <remarks>Right-to-left reading and right alignment apply on every platform; the desktop options only on Windows.</remarks>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton, MessageBoxOptions options)
      => Show(RequireBackend(), null, text, caption, buttons, icon, defaultButton, options);

  /// <summary>Shows <paramref name="text"/> owned by <paramref name="owner"/> with the given buttons and icon, <paramref name="defaultButton"/> focused.</summary>
  /// <exception cref="InvalidOperationException">The owner is unrealized and no application message loop is running.</exception>
  public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
      => Show(owner.OwnerForm()?.Backend ?? RequireBackend(), owner.OwnerForm(), text, caption, buttons, icon, defaultButton, MessageBoxOptions.None);

  /// <summary>Shows <paramref name="text"/> owned by <paramref name="owner"/> with the given buttons, icon, focused button and <paramref name="options"/>.</summary>
  /// <exception cref="InvalidOperationException">The owner is unrealized and no application message loop is running.</exception>
  public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton, MessageBoxOptions options)
      => Show(owner.OwnerForm()?.Backend ?? RequireBackend(), owner.OwnerForm(), text, caption, buttons, icon, defaultButton, options);

  /// <summary>
  /// Shows <paramref name="text"/> with the given buttons, icon, focused button and <paramref name="options"/>, and a
  /// Help button when <paramref name="displayHelpButton"/> is set: pressing it raises <see cref="Control.HelpRequested"/>
  /// on the active form, as WinForms does, and leaves the box open.
  /// </summary>
  /// <remarks>A box with a Help button is the toolkit's owner-drawn one on every platform; without, it is the platform's.</remarks>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton, MessageBoxOptions options,
      bool displayHelpButton)
      => displayHelpButton
          ? ShowOwnerDrawn(RequireBackend(), null, text, caption, buttons, icon, null, defaultButton, RequestHelp)
          : Show(text, caption, buttons, icon, defaultButton, options);

  /// <summary>
  /// Shows <paramref name="text"/> with a Help button that opens <paramref name="helpFilePath"/> (see
  /// <see cref="Help.ShowHelp(Control?, string)"/>) and leaves the box open.
  /// </summary>
  /// <remarks>A box with a Help button is the toolkit's owner-drawn one on every platform.</remarks>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton, MessageBoxOptions options,
      string helpFilePath)
      => ShowWithHelp(null, text, caption, buttons, icon, defaultButton, helpFilePath, HelpNavigator.TableOfContents, null);

  /// <summary>Shows <paramref name="text"/> with a Help button that opens the topic <paramref name="keyword"/> of <paramref name="helpFilePath"/>.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton, MessageBoxOptions options,
      string helpFilePath, string keyword)
      => ShowWithHelp(null, text, caption, buttons, icon, defaultButton, helpFilePath, string.IsNullOrEmpty(keyword) ? HelpNavigator.TableOfContents : HelpNavigator.Topic, keyword);

  /// <summary>Shows <paramref name="text"/> with a Help button that opens the part <paramref name="navigator"/> names of <paramref name="helpFilePath"/>.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton, MessageBoxOptions options,
      string helpFilePath, HelpNavigator navigator)
      => ShowWithHelp(null, text, caption, buttons, icon, defaultButton, helpFilePath, navigator, null);

  /// <summary>Shows <paramref name="text"/> with a Help button that opens <paramref name="helpFilePath"/> at <paramref name="navigator"/> and <paramref name="param"/>.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton, MessageBoxOptions options,
      string helpFilePath, HelpNavigator navigator, object? param)
      => ShowWithHelp(null, text, caption, buttons, icon, defaultButton, helpFilePath, navigator, param);

  /// <summary>Shows <paramref name="text"/> owned by <paramref name="owner"/> with a Help button that opens <paramref name="helpFilePath"/>.</summary>
  /// <exception cref="InvalidOperationException">The owner is unrealized and no application message loop is running.</exception>
  public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton,
      MessageBoxOptions options, string helpFilePath)
      => ShowWithHelp(owner, text, caption, buttons, icon, defaultButton, helpFilePath, HelpNavigator.TableOfContents, null);

  /// <summary>Shows <paramref name="text"/> owned by <paramref name="owner"/> with a Help button that opens the topic <paramref name="keyword"/>.</summary>
  /// <exception cref="InvalidOperationException">The owner is unrealized and no application message loop is running.</exception>
  public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton,
      MessageBoxOptions options, string helpFilePath, string keyword)
      => ShowWithHelp(owner, text, caption, buttons, icon, defaultButton, helpFilePath, string.IsNullOrEmpty(keyword) ? HelpNavigator.TableOfContents : HelpNavigator.Topic, keyword);

  /// <summary>Shows <paramref name="text"/> owned by <paramref name="owner"/> with a Help button that opens the part <paramref name="navigator"/> names.</summary>
  /// <exception cref="InvalidOperationException">The owner is unrealized and no application message loop is running.</exception>
  public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton,
      MessageBoxOptions options, string helpFilePath, HelpNavigator navigator)
      => ShowWithHelp(owner, text, caption, buttons, icon, defaultButton, helpFilePath, navigator, null);

  /// <summary>Shows <paramref name="text"/> owned by <paramref name="owner"/> with a Help button that opens <paramref name="helpFilePath"/> at <paramref name="navigator"/> and <paramref name="param"/>.</summary>
  /// <exception cref="InvalidOperationException">The owner is unrealized and no application message loop is running.</exception>
  public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton,
      MessageBoxOptions options, string helpFilePath, HelpNavigator navigator, object? param)
      => ShowWithHelp(owner, text, caption, buttons, icon, defaultButton, helpFilePath, navigator, param);

  /// <summary>The help overloads' funnel: the owner-drawn box with a Help button that opens the help target, the box staying open.</summary>
  private static DialogResult ShowWithHelp(IWin32Window? owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton,
      string helpFilePath, HelpNavigator navigator, object? param) {
    var form = owner?.OwnerForm();
    var backend = form?.Backend ?? RequireBackend();
    return ShowOwnerDrawn(backend, form, text, caption, buttons, icon, null, defaultButton,
      () => Help.ShowHelp(form, helpFilePath ?? string.Empty, navigator, param));
  }

  /// <summary>The Help button of <c>displayHelpButton</c>: asks the active form for help, as a WM_HELP from the box does in WinForms.</summary>
  private static void RequestHelp() {
    if (Form.ActiveForm is { } active)
      active.RaiseHelpRequested(new(System.Drawing.Point.Empty));
  }

  /// <summary>Shows the message box on an explicit backend. Intended for tests.</summary>
  internal static DialogResult Show(IPlatformBackend backend, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
      => Show(backend, null, text, caption, buttons, icon);

  internal static DialogResult Show(IPlatformBackend backend, Form? owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
      => Show(backend, owner, text, caption, buttons, icon, MessageBoxDefaultButton.Button1, MessageBoxOptions.None);

  /// <summary>The single funnel every standard overload ends in: the themed box when it is chosen
  /// (<see cref="UseOwnerDrawn"/>), otherwise the platform's, owned by the owner's window peer.</summary>
  internal static DialogResult Show(IPlatformBackend backend, Form? owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon,
      MessageBoxDefaultButton defaultButton, MessageBoxOptions options)
      => PrefersOwnerDrawn(backend.Theme)
          ? ShowOwnerDrawn(backend, owner, text, caption, buttons, icon, null, defaultButton)
          : ShowNative(backend, owner, text, caption, buttons, icon, defaultButton, options);

  /// <summary>The platform's box, counted as a modal loop of the thread (<see cref="Application.EnterThreadModal"/>).</summary>
  private static DialogResult ShowNative(IPlatformBackend backend, Form? owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon,
      MessageBoxDefaultButton defaultButton, MessageBoxOptions options) {
    Application.BeginModal();
    try {
      return defaultButton == MessageBoxDefaultButton.Button1 && options == MessageBoxOptions.None
          ? backend.ShowMessageBox(text ?? string.Empty, caption ?? string.Empty, buttons, icon, owner?.WindowPeer)
          : backend.ShowMessageBox(text ?? string.Empty, caption ?? string.Empty, buttons, icon, defaultButton, options, owner?.WindowPeer);
    } finally {
      Application.EndModal();
    }
  }

  /// <summary>Whether the standard overloads draw the box themselves under <paramref name="theme"/>.</summary>
  internal static bool PrefersOwnerDrawn(ITheme theme)
      => UseOwnerDrawn ?? (!theme.IsHighContrast && IsDark(theme.WindowBackground));

  /// <summary>Whether a background reads as dark: its relative luminance is below half.</summary>
  private static bool IsDark(System.Drawing.Color color)
      => ((0.2126 * color.R) + (0.7152 * color.G) + (0.0722 * color.B)) < 127.5;

  // --- Custom icon and custom buttons (owner-drawn) ---------------------------------------------
  // The native dialog cannot show an arbitrary image (let alone an animated one) or arbitrary button
  // labels, so these overloads render an owner-drawn dialog instead. A custom icon may be any
  // IImage, including an AnimatedImage, which animates in the box.

  /// <summary>Shows a message box with a custom <paramref name="icon"/> image (still or an
  /// <see cref="AnimatedImage"/>) and the given standard button set.</summary>
  public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, IImage icon)
      => ShowOwnerDrawn(RequireBackend(), null, text, caption, buttons, MessageBoxIcon.None, icon);

  /// <summary>Shows a message box owned by <paramref name="owner"/> with a custom <paramref name="icon"/>
  /// image and the given standard button set.</summary>
  public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, IImage icon)
      => ShowOwnerDrawn(owner.OwnerForm()?.Backend ?? RequireBackend(), owner.OwnerForm(), text, caption, buttons, MessageBoxIcon.None, icon);

  /// <summary>
  /// Shows a message box with arbitrary <paramref name="buttonLabels"/> (left to right) and an
  /// optional custom <paramref name="icon"/> or standard <paramref name="standardIcon"/> glyph, and
  /// returns the zero-based index of the button pressed, or -1 if the dialog was closed another way.
  /// </summary>
  public static int Show(string text, string caption, IReadOnlyList<string> buttonLabels, IImage? icon = null, MessageBoxIcon standardIcon = MessageBoxIcon.None)
      => ShowCustomButtons(RequireBackend(), null, text, caption, buttonLabels, icon, standardIcon);

  /// <summary>The owner-taking counterpart of <see cref="Show(string, string, IReadOnlyList{string}, IImage, MessageBoxIcon)"/>.</summary>
  public static int Show(IWin32Window owner, string text, string caption, IReadOnlyList<string> buttonLabels, IImage? icon = null, MessageBoxIcon standardIcon = MessageBoxIcon.None)
      => ShowCustomButtons(owner.OwnerForm()?.Backend ?? RequireBackend(), owner.OwnerForm(), text, caption, buttonLabels, icon, standardIcon);

  /// <summary>Custom-button overload on an explicit backend. Intended for tests.</summary>
  internal static int Show(IPlatformBackend backend, string text, string caption, IReadOnlyList<string> buttonLabels, IImage? icon, MessageBoxIcon standardIcon)
      => ShowCustomButtons(backend, null, text, caption, buttonLabels, icon, standardIcon);

  /// <summary>Standard-buttons + custom-icon overload on an explicit backend. Intended for tests.</summary>
  internal static DialogResult Show(IPlatformBackend backend, string text, string caption, MessageBoxButtons buttons, IImage icon)
      => ShowOwnerDrawn(backend, null, text, caption, buttons, MessageBoxIcon.None, icon);

  /// <summary>Runs the owner-drawn dialog for a standard button set with a custom icon and maps the
  /// clicked index back to a <see cref="DialogResult"/>.</summary>
  private static DialogResult ShowOwnerDrawn(IPlatformBackend backend, Form? owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon standardIcon, IImage? icon,
      MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1, Action? help = null) {
    var set = StandardButtons(buttons);
    var focused = defaultButton == MessageBoxDefaultButton.Button1 ? set.Default : Math.Min((int)defaultButton >> 8, set.Labels.Length - 1);
    var form = new MessageBoxForm(backend, text ?? string.Empty, caption ?? string.Empty, icon, standardIcon, set.Labels, focused, set.Cancel, help);
    ConfiguredForTest?.Invoke(form);
    form.ShowDialog(owner, backend);
    return form.ClickedIndex >= 0 ? set.Results[form.ClickedIndex] : DialogResult.Cancel;
  }

  /// <summary>Runs the owner-drawn dialog for arbitrary button labels and returns the clicked index.</summary>
  private static int ShowCustomButtons(IPlatformBackend backend, Form? owner, string text, string caption, IReadOnlyList<string> labels, IImage? icon, MessageBoxIcon standardIcon) {
    ArgumentNullException.ThrowIfNull(labels);
    if (labels.Count == 0)
      throw new ArgumentException("At least one button label is required.", nameof(labels));

    var form = new MessageBoxForm(backend, text ?? string.Empty, caption ?? string.Empty, icon, standardIcon, labels, 0, -1);
    ConfiguredForTest?.Invoke(form);
    form.ShowDialog(owner, backend);
    return form.ClickedIndex;
  }

  /// <summary>The captions, results and default/cancel indices for a standard button set.</summary>
  private static (string[] Labels, DialogResult[] Results, int Default, int Cancel) StandardButtons(MessageBoxButtons buttons) {
    var (results, defaultIndex, cancelIndex) = buttons switch {
      MessageBoxButtons.OKCancel => (new[] { DialogResult.OK, DialogResult.Cancel }, 0, 1),
      MessageBoxButtons.AbortRetryIgnore => ([DialogResult.Abort, DialogResult.Retry, DialogResult.Ignore], 1, -1),
      MessageBoxButtons.YesNoCancel => ([DialogResult.Yes, DialogResult.No, DialogResult.Cancel], 0, 2),
      MessageBoxButtons.YesNo => ([DialogResult.Yes, DialogResult.No], 0, -1),
      MessageBoxButtons.RetryCancel => ([DialogResult.Retry, DialogResult.Cancel], 0, 1),
      MessageBoxButtons.CancelTryContinue => ([DialogResult.Cancel, DialogResult.TryAgain, DialogResult.Continue], 1, 0),
      _ => ([DialogResult.OK], 0, 0),
    };

    var labels = new string[results.Length];
    for (var i = 0; i < results.Length; ++i)
      labels[i] = ButtonCaptions?.Invoke(results[i]) is { Length: > 0 } localised ? localised : EnglishCaption(results[i]);

    return (labels, results, defaultIndex, cancelIndex);
  }

  /// <summary>The English caption of a standard button: spelled out, since an enum's name is not kept under trimming.</summary>
  private static string EnglishCaption(DialogResult result) => result switch {
    DialogResult.OK => "OK",
    DialogResult.Cancel => "Cancel",
    DialogResult.Abort => "Abort",
    DialogResult.Retry => "Retry",
    DialogResult.Ignore => "Ignore",
    DialogResult.Yes => "Yes",
    DialogResult.No => "No",
    DialogResult.TryAgain => "Try Again",
    DialogResult.Continue => "Continue",
    _ => string.Empty,
  };

  /// <summary>Test seam: configure the freshly-built owner-drawn dialog (for example to script a
  /// button click through the backend's modal action) before it runs modally.</summary>
  internal static Action<MessageBoxForm>? ConfiguredForTest;

  /// <summary>The running application backend, or the classic "no message loop" complaint.</summary>
  private static IPlatformBackend RequireBackend()
      => Application.Current ?? throw new InvalidOperationException(
          "MessageBox.Show needs a running backend — call it from inside Application.Run.");
}
