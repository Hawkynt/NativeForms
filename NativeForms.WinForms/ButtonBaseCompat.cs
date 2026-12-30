using System.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// WinForms' <c>System.Windows.Forms.FlatButtonAppearance</c>: the colours of a flat or popup button, as one
/// object. It holds nothing itself; every member reads and writes the button's own <c>Flat…</c> property.
/// </summary>
/// <param name="owner">The button whose colours this edits.</param>
public sealed class FlatButtonAppearance(ButtonBase owner) {
  /// <summary>The frame of a flat face; <see cref="ButtonBase.FlatBorderColor"/>.</summary>
  public Color BorderColor {
    get => owner.FlatBorderColor;
    set => owner.FlatBorderColor = value;
  }

  /// <summary>The frame's width in pixels; <see cref="ButtonBase.FlatBorderSize"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int BorderSize {
    get => owner.FlatBorderSize;
    set => owner.FlatBorderSize = value;
  }

  /// <summary>The fill of a checked toggle; <see cref="ButtonBase.FlatCheckedBackColor"/>.</summary>
  public Color CheckedBackColor {
    get => owner.FlatCheckedBackColor;
    set => owner.FlatCheckedBackColor = value;
  }

  /// <summary>The fill while pressed; <see cref="ButtonBase.FlatMouseDownBackColor"/>.</summary>
  public Color MouseDownBackColor {
    get => owner.FlatMouseDownBackColor;
    set => owner.FlatMouseDownBackColor = value;
  }

  /// <summary>The fill under the pointer; <see cref="ButtonBase.FlatMouseOverBackColor"/>.</summary>
  public Color MouseOverBackColor {
    get => owner.FlatMouseOverBackColor;
    set => owner.FlatMouseOverBackColor = value;
  }
}

/// <summary>WinForms members of <c>System.Windows.Forms.ButtonBase</c> that NativeForms buttons carry in another shape.</summary>
public static class ButtonBaseCompat {
  extension(ButtonBase button) {
    /// <summary>
    /// The flat colours as WinForms' <c>ButtonBase.FlatAppearance</c> object, so
    /// <c>button.FlatAppearance.BorderSize = 0;</c> compiles and works unchanged. Each read hands out a
    /// view onto the button's <c>Flat…</c> properties, which are what the NativeForms designer shows.
    /// </summary>
    /// <example>
    /// <code>
    /// go.FlatStyle = FlatStyle.Flat;
    /// go.FlatAppearance.BorderColor = Color.SteelBlue;
    /// go.FlatAppearance.MouseOverBackColor = Color.AliceBlue;
    /// </code>
    /// </example>
    public FlatButtonAppearance FlatAppearance {
      get {
        ArgumentNullException.ThrowIfNull(button);
        return new(button);
      }
    }
  }
}
