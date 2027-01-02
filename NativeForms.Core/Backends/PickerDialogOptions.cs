using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends;

/// <summary>The behaviour switches of a colour dialog (<see cref="ColorDialogOptions.Flags"/>).</summary>
[Flags]
public enum ColorDialogFlags {
  /// <summary>Nothing set.</summary>
  None = 0,

  /// <summary>The user may open the custom-colour editor.</summary>
  AllowFullOpen = 1 << 0,

  /// <summary>The custom-colour editor is open from the start.</summary>
  FullOpen = 1 << 1,

  /// <summary>Every available colour is offered, not only the basic set.</summary>
  AnyColor = 1 << 2,

  /// <summary>Only solid (undithered) colours may be picked.</summary>
  SolidColorOnly = 1 << 3,

  /// <summary>The dialog shows a Help button (<see cref="ColorDialogOptions.HelpRequested"/>).</summary>
  ShowHelp = 1 << 4,
}

/// <summary>
/// Everything a backend needs to show the native colour picker — the marshalled form of
/// <see cref="ColorDialog"/>, passed by <c>in</c> reference through
/// <see cref="IPlatformBackend.ShowColorDialog(in ColorDialogOptions)"/>.
/// </summary>
public readonly struct ColorDialogOptions {
  /// <summary>The colour preselected.</summary>
  public Color Color { get; init; }

  /// <summary>The behaviour switches; see <see cref="ColorDialogFlags"/>.</summary>
  public ColorDialogFlags Flags { get; init; }

  /// <summary>Called when the user presses the Help button <see cref="ColorDialogFlags.ShowHelp"/> asked for.</summary>
  public Action? HelpRequested { get; init; }

  /// <summary>
  /// The 16 custom colour slots as <c>0x00BBGGRR</c> values (<see cref="ColorDialog.CustomColors"/>): the dialog opens
  /// with them, and a backend that offers them writes the user's back into the array. Null where none are kept.
  /// </summary>
  public int[]? CustomColors { get; init; }

  /// <summary>The window the dialog opens over and blocks, or <see langword="null"/> for none (<see cref="CommonDialog.ShowDialog(IWin32Window?)"/>).</summary>
  public IWindowPeer? Owner { get; init; }

  /// <summary>Whether <paramref name="flag"/> is set in <see cref="Flags"/>.</summary>
  public bool Has(ColorDialogFlags flag) => (this.Flags & flag) == flag;
}

/// <summary>The behaviour switches of a font dialog (<see cref="FontDialogOptions.Flags"/>).</summary>
[Flags]
public enum FontDialogFlags {
  /// <summary>Nothing set.</summary>
  None = 0,

  /// <summary>The user may change the character set (script) of the font.</summary>
  AllowScriptChange = 1 << 0,

  /// <summary>Simulated (synthesised bold or italic) styles are offered.</summary>
  AllowSimulations = 1 << 1,

  /// <summary>Vector fonts are offered.</summary>
  AllowVectorFonts = 1 << 2,

  /// <summary>Vertical (<c>@</c>-prefixed) fonts are offered.</summary>
  AllowVerticalFonts = 1 << 3,

  /// <summary>Only fixed-pitch fonts are offered.</summary>
  FixedPitchOnly = 1 << 4,

  /// <summary>A typed font or style that does not exist is refused.</summary>
  FontMustExist = 1 << 5,

  /// <summary>Only fonts for non-symbol character sets are offered.</summary>
  ScriptsOnly = 1 << 6,

  /// <summary>The dialog shows an Apply button (<see cref="FontDialogOptions.Apply"/>).</summary>
  ShowApply = 1 << 7,

  /// <summary>The dialog offers a text colour (needs <see cref="ShowEffects"/>).</summary>
  ShowColor = 1 << 8,

  /// <summary>The dialog offers underline and strikeout.</summary>
  ShowEffects = 1 << 9,

  /// <summary>The dialog shows a Help button (<see cref="FontDialogOptions.HelpRequested"/>).</summary>
  ShowHelp = 1 << 10,
}

/// <summary>
/// Everything a backend needs to show the native font picker — the marshalled form of
/// <see cref="FontDialog"/>, passed by <c>in</c> reference through
/// <see cref="IPlatformBackend.ShowFontDialog(in FontDialogOptions)"/>.
/// </summary>
public readonly struct FontDialogOptions {
  /// <summary>The font preselected.</summary>
  public Font Font { get; init; }

  /// <summary>The text colour preselected (shown with <see cref="FontDialogFlags.ShowColor"/>).</summary>
  public Color Color { get; init; }

  /// <summary>The behaviour switches; see <see cref="FontDialogFlags"/>.</summary>
  public FontDialogFlags Flags { get; init; }

  /// <summary>The smallest point size offered, or 0 for no limit.</summary>
  public int MinSize { get; init; }

  /// <summary>The largest point size offered, or 0 for no limit.</summary>
  public int MaxSize { get; init; }

  /// <summary>Called when the user presses the Help button <see cref="FontDialogFlags.ShowHelp"/> asked for.</summary>
  public Action? HelpRequested { get; init; }

  /// <summary>Called with the current choice when the user presses Apply (<see cref="FontDialogFlags.ShowApply"/>).</summary>
  public Action<FontDialogResult>? Apply { get; init; }

  /// <summary>The window the dialog opens over and blocks, or <see langword="null"/> for none (<see cref="CommonDialog.ShowDialog(IWin32Window?)"/>).</summary>
  public IWindowPeer? Owner { get; init; }

  /// <summary>Whether <paramref name="flag"/> is set in <see cref="Flags"/>.</summary>
  public bool Has(FontDialogFlags flag) => (this.Flags & flag) == flag;
}

/// <summary>What a font dialog answered: the font, with underline and strikeout in its style, and the text colour.</summary>
public readonly record struct FontDialogResult(Font Font, Color Color);
