using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// One page of a <see cref="TabControl"/>: a <see cref="Panel"/> whose <see cref="Control.Text"/> is
/// the tab caption and whose children fill the tab control's content area. Pages are managed through
/// <see cref="TabControl.TabPages"/> — the tab control owns their bounds and visibility.
/// </summary>
[DesignerCategory("Containers and layout")]
public class TabPage : Panel {
  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.PageTab;

  /// <summary>Creates an untitled page.</summary>
  public TabPage() { }

  /// <summary>Creates a page with the given tab caption.</summary>
  public TabPage(string text) => this.Text = text;

  /// <summary>The page <paramref name="comp"/> sits on (itself for a page), or <see langword="null"/> for a
  /// control on no page and for anything that is no control.</summary>
  public static TabPage? GetTabPageOfComponent(object? comp) {
    for (var control = comp as Control; control is not null; control = control.Parent)
      if (control is TabPage page)
        return page;
    return null;
  }

  /// <summary>
  /// The index of this page's icon in the owning <see cref="TabControl.ImageList"/>, or -1 for no
  /// icon. The icon is painted before the caption in the tab header.
  /// </summary>
  public int ImageIndex {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      (this.Parent as TabControl)?.OnPageCaptionChanged();
    }
  } = -1;

  /// <summary>The key of this page's icon in the owning <see cref="TabControl.ImageList"/>, used when
  /// <see cref="ImageIndex"/> is unset (&lt; 0). The index takes precedence when both are set.</summary>
  public string? ImageKey {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      (this.Parent as TabControl)?.OnPageCaptionChanged();
    }
  }

  /// <summary>The text that pops up while the pointer rests on this page's tab, when the owning
  /// <see cref="TabControl.ShowToolTips"/> is on; empty by default.</summary>
  public string ToolTipText {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The concrete icon index, resolving <see cref="ImageKey"/> against <paramref name="images"/>.</summary>
  internal int ResolveImageIndex(ImageList? images) => ImageList.ResolveIndex(images, this.ImageIndex, this.ImageKey);

  /// <inheritdoc/>
  protected override void OnTextChanged(EventArgs e) {
    base.OnTextChanged(e);
    (this.Parent as TabControl)?.OnPageCaptionChanged();
  }
}
