using System.ComponentModel;
using System.Drawing;
using System.Text;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The dialog <see cref="Application.OnThreadException(Exception)"/> shows for an exception nobody
/// handled: the error glyph, the message, and Details / Continue / Quit, laid out as Windows Forms lays
/// out its own. Details unfolds the exception text below the buttons. <see cref="Form.ShowDialog(IWin32Window?)"/>
/// answers <see cref="DialogResult.Cancel"/> for Continue and <see cref="DialogResult.Abort"/> for Quit;
/// a <see cref="WarningException"/> offers only Continue (and Help, answering
/// <see cref="DialogResult.Yes"/>, when it names a help URL).
/// </summary>
/// <remarks>
/// The Windows Forms dialog also lists the loaded assemblies in its details; that needs reflection, so
/// this one shows the exception text only.
/// </remarks>
public class ThreadExceptionDialog : Form {
  // Windows Forms' layout constants, in 96-dpi units.
  private const int _MaxWidth = 440;
  private const int _MaxHeight = 325;
  private const int _PaddingWidth = 84;
  private const int _PaddingHeight = 26;
  private const int _MaxTextWidth = 180;
  private const int _MaxTextHeight = 40;
  private const int _ButtonTopPadding = 31;
  private const int _ButtonDetailsLeftPadding = 8;
  private const int _MessageTopPadding = 8;
  private const int _HeightPadding = 8;
  private const int _ButtonWidth = 130;
  private const int _ButtonHeight = 23;
  private const int _ButtonAlignmentWidth = 135;
  private const int _ButtonAlignmentPadding = 5;
  private const int _DetailsWidthPadding = 16;
  private const int _DetailsHeight = 154;
  private const int _PictureSize = 64;
  private const int _ExceptionMessageVerticalPadding = 4;

  private const string _ErrorText = "Unhandled exception has occurred in your application. If you click Continue, the application will ignore this error and attempt to continue. If you click Quit, the application will close immediately.\n\n{0}.";
  private const string _SecurityErrorText = "Application attempted to perform an operation not allowed by the security policy. To grant this application the required permission, contact your system administrator.\n\n{0}.";
  private const string _WarningText = "{0}.";

  private readonly int _heightPadding;
  private bool _detailsVisible;

  /// <summary>Test seam: sees the dialog <see cref="Application.OnThreadException(Exception)"/> built,
  /// before it runs modally.</summary>
  internal static Action<ThreadExceptionDialog>? ConfiguredForTest;

  /// <summary>Builds the dialog for <paramref name="t"/>, measured on the running backend.</summary>
  public ThreadExceptionDialog(Exception t) : this(t, Application.Current ?? BackendRegistry.TryResolve()) { }

  /// <summary>Builds the dialog for <paramref name="t"/>, measured on <paramref name="backend"/>
  /// (estimated when there is none).</summary>
  internal ThreadExceptionDialog(Exception t, IPlatformBackend? backend) {
    ArgumentNullException.ThrowIfNull(t);
    var scale = backend?.GetDpiScale() ?? 1d;
    int Scaled(int value) => (int)Math.Round(value * scale);
    _heightPadding = Scaled(_HeightPadding);

    this.ContinueButton = new Button { Text = "&Continue", DialogResult = DialogResult.Cancel };
    this.QuitButton = new Button { Text = "&Quit", DialogResult = DialogResult.Abort };
    this.HelpTopicButton = new Button { Text = "&Help", DialogResult = DialogResult.Yes };
    this.DetailsButton = new Button { Text = "&Details" };
    this.DetailsButton.Click += (_, _) => this.ToggleDetails();

    string format;
    string text;
    Button[] buttons;
    var hasDetails = false;
    if (t is WarningException warning) {
      format = _WarningText;
      text = warning.Message;
      buttons = warning.HelpUrl is null ? [this.ContinueButton] : [this.ContinueButton, this.HelpTopicButton];
    } else {
      format = t is System.Security.SecurityException ? _SecurityErrorText : _ErrorText;
      text = t.Message;
      hasDetails = true;
      buttons = [this.DetailsButton, this.ContinueButton, this.QuitButton];
    }

    if (text.Length == 0)
      text = t.GetType().Name;

    this.Message = string.Format(System.Globalization.CultureInfo.CurrentCulture, format, text.TrimEnd('.'));

    var font = backend is null ? this.Font : Application.ThemeFor(backend).DefaultFont;
    var (textWidth, textHeight) = MeasureWrapped(backend, this.Message, font, Scaled(_MaxWidth - _PaddingWidth));
    textHeight += Scaled(_ExceptionMessageVerticalPadding);
    textWidth = Math.Max(textWidth, Scaled(_MaxTextWidth));
    textHeight = Math.Min(textHeight, Scaled(_MaxHeight));

    var width = textWidth + Scaled(_PaddingWidth);
    var buttonTop = Math.Max(textHeight, Scaled(_MaxTextHeight)) + Scaled(_PaddingHeight);

    this.Text = ActiveForm is { Text.Length: > 0 } active ? active.Text : AppDomain.CurrentDomain.FriendlyName;
    this.AcceptButton = this.ContinueButton;
    this.CancelButton = this.ContinueButton;
    this.FormBorderStyle = FormBorderStyle.FixedDialog;
    this.MaximizeBox = false;
    this.MinimizeBox = false;
    this.StartPosition = FormStartPosition.CenterScreen;
    this.TopMost = true;
    this.ClientSize = new(width, buttonTop + Scaled(_ButtonTopPadding));

    var picture = Scaled(_PictureSize);
    this.Controls.Add(new MessageBoxIconGlyph(t is System.Security.SecurityException ? MessageBoxIcon.Information : MessageBoxIcon.Error) {
      Bounds = new(picture / 8, picture / 8, picture * 3 / 4, picture * 3 / 4),
    });

    var maxTextHeight = Scaled(_MaxTextHeight);
    this.Controls.Add(new Label {
      Bounds = new(picture, Scaled(_MessageTopPadding) + ((maxTextHeight - Math.Min(textHeight, maxTextHeight)) / 2), textWidth, textHeight),
      Text = this.Message,
      UseMnemonic = false,
    });

    var buttonWidth = Scaled(_ButtonWidth);
    var buttonHeight = Scaled(_ButtonHeight);
    var detailsLeft = Scaled(_ButtonDetailsLeftPadding);
    var start = 0;
    if (hasDetails) {
      this.DetailsButton.Bounds = new(detailsLeft, buttonTop, buttonWidth, buttonHeight);
      this.Controls.Add(this.DetailsButton);
      start = 1;
    }

    var alignment = Scaled(_ButtonAlignmentWidth);
    var left = width - detailsLeft - (((buttons.Length - start) * alignment) - Scaled(_ButtonAlignmentPadding));
    for (var i = start; i < buttons.Length; ++i) {
      buttons[i].Bounds = new(left, buttonTop, buttonWidth, buttonHeight);
      this.Controls.Add(buttons[i]);
      left += alignment;
    }

    this.DetailsBox = new TextBox {
      Text = Details(t),
      ScrollBars = ScrollBars.Both,
      Multiline = true,
      ReadOnly = true,
      WordWrap = false,
      TabStop = false,
      AcceptsReturn = false,
      Bounds = new(detailsLeft, buttonTop + Scaled(_ButtonTopPadding), width - Scaled(_DetailsWidthPadding), Scaled(_DetailsHeight)),
      Visible = false,
    };
    this.Controls.Add(this.DetailsBox);
  }

  /// <summary>The message the dialog shows: the explanation and the exception's message.</summary>
  internal string Message { get; }

  /// <summary>Unfolds and folds <see cref="DetailsBox"/>.</summary>
  internal Button DetailsButton { get; }

  /// <summary>Closes the dialog with <see cref="DialogResult.Cancel"/>: the application goes on.</summary>
  internal Button ContinueButton { get; }

  /// <summary>Closes the dialog with <see cref="DialogResult.Abort"/>: the application ends.</summary>
  internal Button QuitButton { get; }

  /// <summary>Closes the dialog with <see cref="DialogResult.Yes"/>: the warning's help opens.</summary>
  internal Button HelpTopicButton { get; }

  /// <summary>The exception text, hidden until <see cref="DetailsButton"/> unfolds it.</summary>
  internal TextBox DetailsBox { get; }

  /// <summary>Grows the dialog by the details box and shows it, or the reverse.</summary>
  private void ToggleDetails() {
    var delta = this.DetailsBox.Height + _heightPadding;
    this.Height += _detailsVisible ? -delta : delta;
    _detailsVisible = !_detailsVisible;
    this.DetailsBox.Visible = _detailsVisible;
  }

  /// <summary>The details text: the exception section of the Windows Forms dialog.</summary>
  private static string Details(Exception t) {
    var text = new StringBuilder();
    text.Append("************** Exception Text **************").AppendLine();
    text.AppendLine(t.ToString());
    return text.ToString();
  }

  /// <summary>The size of <paramref name="text"/> word-wrapped to <paramref name="maxWidth"/>; without a
  /// backend, an estimate of 7 by 15 pixels a character.</summary>
  private static (int Width, int Height) MeasureWrapped(IPlatformBackend? backend, string text, Font font, int maxWidth) {
    Func<string, int> measure = backend is null ? static line => line.Length * 7 : line => backend.MeasureText(line, font).Width;
    var lines = TextWrapper.Wrap(text, maxWidth, measure);
    var lineHeight = backend?.MeasureText("Ag", font).Height ?? 15;
    var width = 0;
    foreach (var line in lines)
      width = Math.Max(width, measure(line));

    return (width, lines.Count * lineHeight);
  }
}
