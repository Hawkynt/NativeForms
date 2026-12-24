using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The frame and the surface: border, scrolling, how the selection looks without focus, and the
// background picture.
public partial class ListView {
  /// <summary>
  /// The frame around the list: <see cref="BorderStyle.Fixed3D"/> (the default) and
  /// <see cref="BorderStyle.FixedSingle"/> draw the theme's field border, as visual styles draw both;
  /// <see cref="BorderStyle.None"/> draws none.
  /// </summary>
  public BorderStyle BorderStyle {
    get => _options?.BorderStyle ?? BorderStyle.Fixed3D;
    set {
      if (this.BorderStyle == value)
        return;

      this.Opt.BorderStyle = value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// Whether the list scrolls when its items do not fit: with <see langword="false"/> there is no scroll
  /// bar, the wheel does nothing and the first rows stay in view, as WinForms' <c>Scrollable</c>.
  /// Defaults to <see langword="true"/>.
  /// </summary>
  public bool Scrollable {
    get => _options?.Scrollable ?? true;
    set {
      if (this.Scrollable == value)
        return;

      this.Opt.Scrollable = value;
      this.ClampScroll();
      this.Invalidate();
    }
  }

  /// <summary>
  /// Whether the selection is hidden while the list does not have focus, as WinForms' <c>HideSelection</c>:
  /// the items stay selected, they are only drawn as if they were not. Defaults to <see langword="true"/>;
  /// set it to <see langword="false"/> to keep the highlight when focus moves on.
  /// </summary>
  public bool HideSelection {
    get => _options?.HideSelection ?? true;
    set {
      if (this.HideSelection == value)
        return;

      this.Opt.HideSelection = value;
      this.Invalidate();
    }
  }

  /// <summary>Whether <see cref="Control.BackgroundImage"/> is repeated over the whole client area instead of
  /// drawn once at the top-left corner: a view of <see cref="Control.BackgroundImageLayout"/>, on for
  /// <see cref="ImageLayout.Tile"/>. Turning it off lays the image out as <see cref="ImageLayout.None"/>, a list
  /// view's default. Defaults to <see langword="false"/>.</summary>
  public bool BackgroundImageTiled {
    get => this.BackgroundImageLayout == ImageLayout.Tile;
    set {
      if (this.BackgroundImageTiled != value)
        this.BackgroundImageLayout = value ? ImageLayout.Tile : ImageLayout.None;
    }
  }

  /// <summary>Whether a selected item is drawn selected right now: always, or only with focus while
  /// <see cref="HideSelection"/> is on.</summary>
  private bool SelectionShown => !this.HideSelection || this.Focused;

  /// <inheritdoc/>
  protected override void OnGotFocus(EventArgs e) {
    base.OnGotFocus(e);
    this.RepaintHiddenSelection();
  }

  /// <inheritdoc/>
  protected override void OnLostFocus(EventArgs e) {
    base.OnLostFocus(e);
    this.RepaintHiddenSelection();
  }

  /// <summary>A focus change shows or hides the selection under <see cref="HideSelection"/>.</summary>
  private void RepaintHiddenSelection() {
    if (this.HideSelection && _selectedIndices.Count > 0)
      this.Invalidate();
  }

  /// <summary>Paints the frame <see cref="BorderStyle"/> asks for.</summary>
  private void PaintBorder(IGraphics g, ITheme theme, int width, int height) {
    if (this.BorderStyle != BorderStyle.None)
      g.DrawRectangle(theme.Border, new Rectangle(0, 0, width - 1, height - 1));
  }
}
