using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The image lists beyond the item icons: state images (in the check slot) and group title images.
public partial class ListView {
  /// <summary>
  /// The state images, as WinForms' <c>StateImageList</c>. With <see cref="CheckBoxes"/> entry 0 stands for
  /// unchecked and entry 1 for checked, replacing the themed check box; without, each item shows the entry
  /// its <see cref="ListViewItem.StateImageIndex"/> names in a slot before its icon, which every item keeps
  /// free while a list is set. The slot takes the list's image size.
  /// </summary>
  public ImageList? StateImageList {
    get => _options?.StateImageList;
    set {
      if (ReferenceEquals(this.StateImageList, value))
        return;

      this.BindImageListAnimation(this.StateImageList, value);
      this.Opt.StateImageList = value;
      this.Invalidate();
    }
  }

  /// <summary>The images group headers show before their caption, by <see cref="ListViewGroup.TitleImageIndex"/>
  /// or <see cref="ListViewGroup.TitleImageKey"/>.</summary>
  public ImageList? GroupImageList {
    get => _options?.GroupImageList;
    set {
      if (ReferenceEquals(this.GroupImageList, value))
        return;

      this.BindImageListAnimation(this.GroupImageList, value);
      this.Opt.GroupImageList = value;
      this.Invalidate();
    }
  }

  /// <summary>Whether items have a leading state slot: a check box or a state image.</summary>
  private bool HasStateSlot => this.CheckBoxes || _options?.StateImageList is not null;

  /// <summary>The size of the state slot: the state images', or the theme's check box.</summary>
  private Size StateSlotSize
      => _options?.StateImageList is { } list ? list.ImageSize : new(this.Theme.CheckBoxSize, this.Theme.CheckBoxSize);

  /// <summary>Paints an item's state slot: its state image when there is one, else the check box (with
  /// <see cref="CheckBoxes"/>), else nothing.</summary>
  private void PaintStateGlyph(IGraphics g, ITheme theme, ListViewItem item, Rectangle box) {
    var index = this.CheckBoxes ? (item.Checked ? 1 : 0) : item.StateImageIndex;
    if (_options?.StateImageList is { } list && index >= 0 && index < list.Count && this.Backend is { } backend) {
      list.Draw(g, backend, theme, index, box, this.Enabled ? ImageDrawState.Normal : ImageDrawState.Disabled);
      return;
    }

    if (this.CheckBoxes)
      GlyphRenderer.DrawCheckBox(g, theme, box, item.Checked);
  }

  /// <summary>Paints a group's title image at <paramref name="left"/>, returning where the caption starts.</summary>
  private int PaintGroupTitleImage(IGraphics g, ITheme theme, ListViewGroup group, int left, int y, int rowHeight) {
    if (_options?.GroupImageList is not { } list || this.Backend is not { } backend)
      return left;

    var index = ImageList.ResolveIndex(list, group.TitleImageIndex, group.TitleImageKey);
    if (index < 0 || index >= list.Count)
      return left;

    var size = list.ImageSize;
    var height = Math.Min(size.Height, Math.Max(0, rowHeight - 2));
    var width = size.Height == 0 ? 0 : size.Width * height / size.Height;
    list.Draw(g, backend, theme, index, new Rectangle(left, y + ((rowHeight - height) / 2), width, height), ImageDrawState.Normal);
    return left + width + _IconGap;
  }
}
