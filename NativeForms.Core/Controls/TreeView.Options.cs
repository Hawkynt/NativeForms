using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>The tree's default images, handed to <see cref="TreeNode"/> when it resolves its icon.</summary>
internal readonly record struct TreeImageDefaults(int ImageIndex, string? ImageKey, int SelectedImageIndex, string? SelectedImageKey);

// The rarely set options: tree-wide images, the selection's look, indent and lines, the frame, owner
// draw and the node mouse events. One reference on the tree until an app sets one of them.
public partial class TreeView {
  /// <summary>The separator <see cref="PathSeparator"/> starts with: a backslash, as in WinForms.</summary>
  internal const string DefaultPathSeparator = "\\";

  /// <summary>The rarely used options and their runtime state, allocated on the first write.</summary>
  private Options? _options;

  /// <summary>The options, created on first use; reads go through <see cref="_options"/> so an untouched tree allocates nothing.</summary>
  private Options Opt => _options ??= new();

  /// <summary>
  /// What a tree needs only once an app asks for it: the WinForms-shaped options, their event slots and the
  /// hover state behind them.
  /// </summary>
  private sealed class Options {
    public int ImageIndex = -1;
    public string? ImageKey;
    public int SelectedImageIndex = -1;
    public string? SelectedImageKey;
    public ImageList? StateImageList;
    public string PathSeparator = DefaultPathSeparator;
    public int Indent = -1;
    public Color LineColor;
    public bool FullRowSelect = true;
    public bool HideSelection = true;
    public bool HotTracking;
    public bool Scrollable = true;
    public BorderStyle BorderStyle = BorderStyle.Fixed3D;
    public TreeViewDrawMode DrawMode;
    public bool Sorted;
    public System.Collections.IComparer? NodeSorter;

    public EventHandler<DrawTreeNodeEventArgs>? DrawNode;
    public EventHandler<TreeNodeMouseClickEventArgs>? NodeMouseClick;
    public EventHandler<TreeNodeMouseClickEventArgs>? NodeMouseDoubleClick;
    public EventHandler<TreeNodeMouseHoverEventArgs>? NodeMouseHover;

    /// <summary>The owner-draw arguments, one instance reused for every node of every paint.</summary>
    public DrawTreeNodeEventArgs? DrawNodeArgs;

    /// <summary>The node under the pointer while hot tracking or hover is wanted, or <see langword="null"/>.</summary>
    public TreeNode? HotNode;

    /// <summary>Fires once the pointer rested on <see cref="HotNode"/>; made on the first hover that needs it.</summary>
    public Timer? HoverTimer;
  }

  // --- Images --------------------------------------------------------------------------------------

  /// <summary>The <see cref="ImageList"/> index of the icon a node shows when it sets no image of its own,
  /// or -1 (the default) for none.</summary>
  public int ImageIndex {
    get => _options?.ImageIndex ?? -1;
    set {
      if (this.ImageIndex == value)
        return;

      this.Opt.ImageIndex = value;
      this.Invalidate();
    }
  }

  /// <summary>The key of the default icon, used when <see cref="ImageIndex"/> is unset (&lt; 0).</summary>
  public string? ImageKey {
    get => _options?.ImageKey;
    set {
      if (this.ImageKey == value)
        return;

      this.Opt.ImageKey = value;
      this.Invalidate();
    }
  }

  /// <summary>The index of the icon a selected node shows when it sets no selected image of its own, or -1
  /// (the default) to keep its normal image.</summary>
  public int SelectedImageIndex {
    get => _options?.SelectedImageIndex ?? -1;
    set {
      if (this.SelectedImageIndex == value)
        return;

      this.Opt.SelectedImageIndex = value;
      this.Invalidate();
    }
  }

  /// <summary>The key of the default selected icon, used when <see cref="SelectedImageIndex"/> is unset (&lt; 0).</summary>
  public string? SelectedImageKey {
    get => _options?.SelectedImageKey;
    set {
      if (this.SelectedImageKey == value)
        return;

      this.Opt.SelectedImageKey = value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// The images for <see cref="TreeNode.StateImageIndex"/>, drawn left of a node's icon. With
  /// <see cref="CheckBoxes"/> on, its first two images replace the check box: image 0 unchecked, image 1 checked.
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

  /// <summary>The tree's default images, for <see cref="TreeNode"/>'s icon resolution.</summary>
  private TreeImageDefaults ImageDefaults
      => _options is { } o ? new(o.ImageIndex, o.ImageKey, o.SelectedImageIndex, o.SelectedImageKey) : new(-1, null, -1, null);

  /// <summary>
  /// The text between the labels of <see cref="TreeNode.FullPath"/>. Defaults to a backslash;
  /// <see langword="null"/> becomes empty.
  /// </summary>
  public string PathSeparator {
    get => _options?.PathSeparator ?? DefaultPathSeparator;
    set => this.Opt.PathSeparator = value ?? string.Empty;
  }

  // --- Geometry and lines --------------------------------------------------------------------------

  /// <summary>
  /// The pixels each level is indented by, which is also the width of the expand glyph's cell. Defaults to
  /// <see cref="ItemHeight"/>.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int Indent {
    get => _options is { Indent: >= 0 } o ? o.Indent : this.ItemHeight;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (_options is { Indent: >= 0 } o && o.Indent == value)
        return;

      this.Opt.Indent = value;
      this.Invalidate();
    }
  }

  /// <summary>The colour of the connector lines, or <see cref="Color.Empty"/> (the default) for the theme's
  /// faint line colour.</summary>
  public Color LineColor {
    get => _options?.LineColor ?? Color.Empty;
    set {
      if (this.LineColor == value)
        return;

      this.Opt.LineColor = value;
      this.Invalidate();
    }
  }

  // --- Selection, hot tracking and the frame -------------------------------------------------------

  /// <summary>
  /// Whether the selection highlight spans the whole row (the default, as GTK and Cocoa trees draw it) or
  /// only the selected node's label. A click anywhere on a row selects its node either way.
  /// </summary>
  public bool FullRowSelect {
    get => _options?.FullRowSelect ?? true;
    set {
      if (this.FullRowSelect == value)
        return;

      this.Opt.FullRowSelect = value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// Whether the selection is hidden while the tree does not have focus, as WinForms' <c>HideSelection</c>:
  /// the node stays selected, it is only drawn as if it were not. Defaults to <see langword="true"/>; set it
  /// to <see langword="false"/> to keep the highlight when focus moves on.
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

  /// <summary>Whether the label of the node under the pointer is drawn as a link (accent colour, underlined).
  /// Defaults to <see langword="false"/>.</summary>
  public bool HotTracking {
    get => _options?.HotTracking ?? false;
    set {
      if (this.HotTracking == value)
        return;

      this.Opt.HotTracking = value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// Whether the tree scrolls when its rows do not fit: with <see langword="false"/> the wheel does nothing,
  /// selecting a node off screen does not scroll to it and the first rows stay in view, as WinForms'
  /// <c>Scrollable</c>. Defaults to <see langword="true"/>.
  /// </summary>
  public bool Scrollable {
    get => _options?.Scrollable ?? true;
    set {
      if (this.Scrollable == value)
        return;

      this.Opt.Scrollable = value;
      if (!value)
        _rows.ScrollTo(0);

      this.Invalidate();
    }
  }

  /// <summary>
  /// The frame around the tree: <see cref="BorderStyle.Fixed3D"/> (the default) and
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

  /// <summary>Whether a selected node is drawn selected right now: always, or only with focus while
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
    if (this.HideSelection && _selectedNode is not null)
      this.Invalidate();
  }
}
