using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The platform's native font picker. <see cref="Font"/> (and <see cref="Color"/>) seed the initial
/// selection and carry the choice after <see cref="DialogResult.OK"/>.
/// </summary>
/// <remarks>
/// The options follow <c>System.Windows.Forms.FontDialog</c> with the same defaults; which platform
/// honours which is listed in <c>docs/backends.md</c>. <see cref="MinSize"/> and <see cref="MaxSize"/>
/// also clamp the answer here, so a platform without size limits cannot hand back a size outside them.
/// </remarks>
public class FontDialog : CommonDialog {
  private const FontDialogFlags _Defaults = FontDialogFlags.AllowScriptChange | FontDialogFlags.AllowSimulations
      | FontDialogFlags.AllowVectorFonts | FontDialogFlags.AllowVerticalFonts | FontDialogFlags.ShowEffects;

  private FontDialogFlags _flags = _Defaults;

  /// <inheritdoc cref="CommonDialog()"/>
  public FontDialog() { }

  /// <inheritdoc cref="CommonDialog(IPlatformBackend)"/>
  internal FontDialog(IPlatformBackend backend) : base(backend) { }

  /// <summary>The chosen font after OK (underline and strikeout in its style); pre-selects the picker before.</summary>
  public Font Font { get; set; } = DefaultTheme.Instance.DefaultFont;

  /// <summary>The chosen text colour after OK, offered while <see cref="ShowColor"/> is set. Default black.</summary>
  public Color Color { get; set; } = Color.Black;

  /// <summary>Whether the user may change the font's character set. Default <see langword="true"/>.</summary>
  public bool AllowScriptChange {
    get => this.Get(FontDialogFlags.AllowScriptChange);
    set => this.Set(FontDialogFlags.AllowScriptChange, value);
  }

  /// <summary>Whether synthesised bold and italic styles are offered. Default <see langword="true"/>.</summary>
  public bool AllowSimulations {
    get => this.Get(FontDialogFlags.AllowSimulations);
    set => this.Set(FontDialogFlags.AllowSimulations, value);
  }

  /// <summary>Whether vector fonts are offered. Default <see langword="true"/>.</summary>
  public bool AllowVectorFonts {
    get => this.Get(FontDialogFlags.AllowVectorFonts);
    set => this.Set(FontDialogFlags.AllowVectorFonts, value);
  }

  /// <summary>Whether vertical fonts are offered. Default <see langword="true"/>.</summary>
  public bool AllowVerticalFonts {
    get => this.Get(FontDialogFlags.AllowVerticalFonts);
    set => this.Set(FontDialogFlags.AllowVerticalFonts, value);
  }

  /// <summary>Whether only fixed-pitch fonts are offered. Default <see langword="false"/>.</summary>
  public bool FixedPitchOnly {
    get => this.Get(FontDialogFlags.FixedPitchOnly);
    set => this.Set(FontDialogFlags.FixedPitchOnly, value);
  }

  /// <summary>Whether a typed font or style that does not exist is refused. Default <see langword="false"/>.</summary>
  public bool FontMustExist {
    get => this.Get(FontDialogFlags.FontMustExist);
    set => this.Set(FontDialogFlags.FontMustExist, value);
  }

  /// <summary>Whether only fonts for non-symbol character sets are offered. Default <see langword="false"/>.</summary>
  public bool ScriptsOnly {
    get => this.Get(FontDialogFlags.ScriptsOnly);
    set => this.Set(FontDialogFlags.ScriptsOnly, value);
  }

  /// <summary>Whether the dialog shows an Apply button, which raises <see cref="Apply"/>. Default <see langword="false"/>.</summary>
  public bool ShowApply {
    get => this.Get(FontDialogFlags.ShowApply);
    set => this.Set(FontDialogFlags.ShowApply, value);
  }

  /// <summary>Whether the dialog offers a text colour (<see cref="Color"/>); needs <see cref="ShowEffects"/>. Default <see langword="false"/>.</summary>
  public bool ShowColor {
    get => this.Get(FontDialogFlags.ShowColor);
    set => this.Set(FontDialogFlags.ShowColor, value);
  }

  /// <summary>Whether the dialog offers underline and strikeout. Default <see langword="true"/>.</summary>
  public bool ShowEffects {
    get => this.Get(FontDialogFlags.ShowEffects);
    set => this.Set(FontDialogFlags.ShowEffects, value);
  }

  /// <summary>Whether the dialog shows a Help button, which raises <see cref="CommonDialog.HelpRequest"/>. Default <see langword="false"/>.</summary>
  public bool ShowHelp {
    get => this.Get(FontDialogFlags.ShowHelp);
    set => this.Set(FontDialogFlags.ShowHelp, value);
  }

  /// <summary>The smallest point size the user may pick, or 0 for no limit.</summary>
  public int MinSize {
    get => field;
    set {
      field = Math.Max(0, value);
      if (this.MaxSize > 0 && field > this.MaxSize)
        this.MaxSize = field;
    }
  }

  /// <summary>The largest point size the user may pick, or 0 for no limit.</summary>
  public int MaxSize {
    get => field;
    set {
      field = Math.Max(0, value);
      if (field > 0 && this.MinSize > field)
        this.MinSize = field;
    }
  }

  /// <summary>
  /// Raised when the user presses the Apply button <see cref="ShowApply"/> shows; <see cref="Font"/>
  /// and <see cref="Color"/> already carry the dialog's current choice.
  /// </summary>
  public event EventHandler? Apply;

  /// <summary>Raises <see cref="Apply"/>.</summary>
  /// <param name="e">No data.</param>
  protected virtual void OnApply(EventArgs e) => this.Apply?.Invoke(this, e);

  /// <summary>Puts every option back to its default: the theme's font in black, no size limits, the default switches.</summary>
  public override void Reset() {
    _flags = _Defaults;
    this.Font = DefaultTheme.Instance.DefaultFont;
    this.Color = Color.Black;
    this.MinSize = 0;
    this.MaxSize = 0;
  }

  /// <inheritdoc/>
  protected override bool RunDialog(nint hwndOwner) => this.RunOnBackend();

  /// <inheritdoc/>
  private protected override DialogResult RunDialog(IPlatformBackend backend) {
    var options = new FontDialogOptions {
      Font = this.Font,
      Color = this.Color,
      Flags = _flags,
      MinSize = this.MinSize,
      MaxSize = this.MaxSize,
      HelpRequested = this.ShowHelp ? this.RaiseHelpRequest : null,
      Owner = this.OwnerWindow,
      Apply = this.ShowApply ? this.Take : null,
    };

    var chosen = backend.ShowFontDialog(in options);
    if (chosen is not { } result)
      return DialogResult.Cancel;

    this.Store(result);
    return DialogResult.OK;
  }

  private void Take(FontDialogResult result) {
    this.Store(result);
    this.OnApply(EventArgs.Empty);
  }

  /// <summary>Keeps a choice, within the size limits, dropping what the dialog was not asked to offer.</summary>
  private void Store(FontDialogResult result) {
    var font = result.Font;
    var size = font.SizeInPoints;
    if (this.MinSize > 0 && size < this.MinSize)
      size = this.MinSize;
    if (this.MaxSize > 0 && size > this.MaxSize)
      size = this.MaxSize;

    var style = font.Style;
    if (!this.ShowEffects)
      style = (style & ~(FontStyle.Underline | FontStyle.Strikeout)) | (this.Font.Style & (FontStyle.Underline | FontStyle.Strikeout));

    this.Font = size == font.SizeInPoints && style == font.Style ? font : new Font(font.Family, size, style);
    if (this.ShowColor && this.ShowEffects)
      this.Color = result.Color;
  }

  private bool Get(FontDialogFlags flag) => (_flags & flag) != 0;

  private void Set(FontDialogFlags flag, bool value) => _flags = value ? _flags | flag : _flags & ~flag;
}
