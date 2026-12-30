using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

[DesignerCategory("Menus and navigation")]
public partial class Ribbon {
  private const int _ApplicationImageGap = 6;
  private bool _hotApplication;

  /// <summary>
  /// The accent-coloured "File" tab at the left end of the tab strip, opening a <see cref="Backstage"/>
  /// or an <see cref="ApplicationMenu"/>; <see langword="null"/> (the default) for none. The other tabs
  /// move right to make room for it.
  /// </summary>
  public RibbonApplicationButton? ApplicationButton {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      if (field is { } old)
        old.Owner = null;

      if (value is not null) {
        value.Owner?.ApplicationButton = null;
        value.Owner = this;
        value.CachedWidth = -1;
      }

      field = value;
      _hotApplication = false;
      this.Invalidate();
    }
  }

  /// <summary>Where the <see cref="ApplicationButton"/> sits in the tab strip, in client pixels; empty without
  /// one. The first tab starts at its right edge.</summary>
  public Rectangle ApplicationButtonBounds {
    get {
      var width = this.ApplicationButtonWidth(this.MeasurementFont());
      return width == 0 ? Rectangle.Empty : new Rectangle(0, 0, width, this.TabStripHeight);
    }
  }

  /// <summary>Whether the backstage of the <see cref="ApplicationButton"/> is open.</summary>
  public bool IsBackstageOpen => this.ApplicationButton?.Backstage is { IsOpen: true };

  /// <summary>The pixel width of the application button in the strip; zero without one. Cached on the
  /// button and dropped with the other measurements when the font or the scale moves.</summary>
  private int ApplicationButtonWidth(Font font) {
    if (this.ApplicationButton is not { } button)
      return 0;

    if (button.CachedWidth >= 0)
      return button.CachedWidth;

    var width = 2 * _TabPadding;
    if (button.Image is not null)
      width += this.QatIconSize + (button.Text.Length > 0 ? this.LogicalToDevice(_ApplicationImageGap) : 0);

    var backend = this.Backend;
    if (button.Text.Length > 0)
      width += backend?.MeasureText(button.Text, font).Width ?? 0;

    // Before realization there is nothing to measure with; do not latch that in.
    if (backend is not null)
      button.CachedWidth = width;

    return width;
  }

  /// <summary>Whether a tab-strip x lies on the application button.</summary>
  private bool HitTestApplicationButton(int x) => this.ApplicationButton is not null && x >= 0 && x < this.ApplicationButtonWidth(this.MeasurementFont());

  /// <summary>Paints the application button at the left end of the strip.</summary>
  private void PaintApplicationButton(IGraphics g, ITheme theme, Font font, int width, int stripHeight) {
    if (this.ApplicationButton is not { } button || width <= 0)
      return;

    var enabled = button.Enabled;
    var back = button.BackColor ?? theme.Accent;
    g.FillRectangle(enabled ? back : theme.DisabledText, new Rectangle(0, 0, width, stripHeight));
    if ((_hotApplication || this.IsBackstageOpen) && enabled)
      g.FillRectangle(theme.SelectionBackground, new Rectangle(0, stripHeight - _UnderlineThickness, width, _UnderlineThickness));

    var x = _TabPadding;
    if (button.Image is { } image) {
      var size = this.QatIconSize;
      IconPlacement.Draw(g, image, new Rectangle(x, (stripHeight - size) / 2, size, size));
      x += size + this.LogicalToDevice(_ApplicationImageGap);
    }

    if (button.Text.Length > 0)
      g.DrawText(button.Text, font, theme.SelectionText, new Rectangle(x, 0, Math.Max(0, width - x - _TabPadding), stripHeight), ContentAlignment.MiddleLeft);
  }

  /// <summary>Opens what the application button shows: its backstage over the form, else its menu
  /// below the button.</summary>
  internal void OpenApplicationSurface(RibbonApplicationButton button) {
    if (button.Backstage is { } backstage) {
      if (this.FindForm() is { } form)
        backstage.Open(form);

      this.Invalidate();
      return;
    }

    if (button.Menu is not { } menu || this.Backend is null)
      return;

    if (menu.IsOpen) {
      menu.Close();
      return;
    }

    menu.Show(this, new Point(0, this.TabStripHeight));
  }
}
