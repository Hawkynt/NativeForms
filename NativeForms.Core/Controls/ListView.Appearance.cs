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

  /// <summary>
  /// A picture painted behind the items, at its own size from the top-left corner, or repeated over the
  /// whole client area while <see cref="BackgroundImageTiled"/> is on. An animated image plays.
  /// </summary>
  public IImage? BackgroundImage {
    get => _options?.BackgroundImage;
    set {
      if (ReferenceEquals(this.BackgroundImage, value))
        return;

      this.Opt.BackgroundImage = value;
      this.Invalidate();
    }
  }

  /// <summary>Whether <see cref="BackgroundImage"/> is repeated over the whole client area instead of drawn
  /// once at the top-left corner. Defaults to <see langword="false"/>.</summary>
  public bool BackgroundImageTiled {
    get => _options?.BackgroundImageTiled ?? false;
    set {
      if (this.BackgroundImageTiled == value)
        return;

      this.Opt.BackgroundImageTiled = value;
      this.Invalidate();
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

  /// <summary>Paints <see cref="BackgroundImage"/>: once at the top-left, or tiled over the client area.</summary>
  private void PaintBackgroundImage(IGraphics g, int width, int height) {
    if (this.CurrentFrameOf(this.BackgroundImage) is not { Width: > 0, Height: > 0 } image)
      return;

    if (!this.BackgroundImageTiled) {
      g.DrawImage(image, new Rectangle(0, 0, image.Width, image.Height));
      return;
    }

    for (var y = 0; y < height; y += image.Height)
      for (var x = 0; x < width; x += image.Width)
        g.DrawImage(image, new Rectangle(x, y, image.Width, image.Height));
  }

  /// <summary>Paints the frame <see cref="BorderStyle"/> asks for.</summary>
  private void PaintBorder(IGraphics g, ITheme theme, int width, int height) {
    if (this.BorderStyle != BorderStyle.None)
      g.DrawRectangle(theme.Border, new Rectangle(0, 0, width - 1, height - 1));
  }
}
