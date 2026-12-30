using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A titled section of <see cref="ListView"/> items. Items join a group through
/// <see cref="ListViewItem.Group"/>; the control renders every group of its
/// <see cref="ListView.Groups"/> collection (in collection order) as an accent-colored header row
/// followed by the member items, with items belonging to no listed group gathered under a trailing
/// default section — matching <c>System.Windows.Forms.ListViewGroup</c>. A group can also collapse
/// (<see cref="CollapsedState"/>), carry a <see cref="Subtitle"/> and a <see cref="TaskLink"/> in its header,
/// a <see cref="Footer"/> row under its items and a title image from <see cref="ListView.GroupImageList"/> —
/// the Vista-era group features, owner-drawn in the theme on every platform.
/// </summary>
public sealed partial class ListViewGroup {
  /// <summary>Creates a group with an empty header.</summary>
  public ListViewGroup() { }

  /// <summary>Creates a group with the given header caption.</summary>
  /// <param name="header">The caption shown in the group's header row.</param>
  public ListViewGroup(string header) => this.Header = header;

  /// <summary>Creates a group with the given key and header caption, as WinForms' <c>ListViewGroup(string, string)</c>.</summary>
  /// <param name="key">The group's <see cref="Name"/>.</param>
  /// <param name="headerText">The caption shown in the group's header row.</param>
  public ListViewGroup(string? key, string? headerText) {
    this.Name = key!;
    this.Header = headerText!;
  }

  /// <summary>Creates a group with the given header caption and its alignment.</summary>
  public ListViewGroup(string header, ContentAlignment headerAlignment) : this(header) => this.HeaderAlignment = headerAlignment;

  /// <summary>The caption shown in the group's header row.</summary>
  public string Header {
    get => field;
    set => this.Set(ref field, value ?? string.Empty, layout: false);
  } = string.Empty;

  /// <summary>A second, quieter caption after <see cref="Header"/>; empty (the default) for none.</summary>
  public string Subtitle {
    get => field;
    set => this.Set(ref field, value ?? string.Empty, layout: false);
  } = string.Empty;

  /// <summary>The text of a row under the group's items; empty (the default) for none. A collapsed group hides it.</summary>
  public string Footer {
    get => field;
    set => this.Set(ref field, value ?? string.Empty, layout: true);
  } = string.Empty;

  /// <summary>A link at the trailing end of the header; clicking it raises <see cref="ListView.GroupTaskLinkClick"/>.
  /// Empty (the default) for none.</summary>
  public string TaskLink {
    get => field;
    set => this.Set(ref field, value ?? string.Empty, layout: false);
  } = string.Empty;

  /// <summary>
  /// Whether the group can collapse, and whether it is: <see cref="ListViewGroupCollapsedState.Default"/>
  /// (the default) cannot, <see cref="ListViewGroupCollapsedState.Expanded"/> shows its items under a
  /// header with a collapse glyph, <see cref="ListViewGroupCollapsedState.Collapsed"/> hides them. A click
  /// on a collapsible header toggles it; every change between the two raises
  /// <see cref="ListView.GroupCollapsedStateChanged"/>.
  /// </summary>
  public ListViewGroupCollapsedState CollapsedState {
    get => field;
    set {
      if (field == value)
        return;

      if (!Enum.IsDefined(value))
        throw new ArgumentOutOfRangeException(nameof(value));

      field = value;
      this.AttachedOwner?.OnGroupChanged(this, layout: true, collapsedStateChanged: true);
    }
  }

  /// <summary>The index of the image the header shows before its caption, in the owner's
  /// <see cref="ListView.GroupImageList"/>, or -1 for none (the default). It wins over <see cref="TitleImageKey"/>.</summary>
  public int TitleImageIndex {
    get => field;
    set => this.Set(ref field, Math.Max(-1, value));
  } = -1;

  /// <summary>The key of the header image in the owner's <see cref="ListView.GroupImageList"/>, used while
  /// <see cref="TitleImageIndex"/> is -1.</summary>
  public string? TitleImageKey {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.AttachedOwner?.OnGroupChanged(this, layout: false, collapsedStateChanged: false);
    }
  }

  /// <summary>Arbitrary caller data associated with the group.</summary>
  public object? Tag { get; set; }

  /// <summary>The list view the group was added to, or <see langword="null"/>.</summary>
  internal ListView? Owner { get; set; }

  /// <summary>The owner while the group is still in its <see cref="ListView.Groups"/>.</summary>
  private ListView? AttachedOwner {
    get {
      if (this.Owner is not { } owner)
        return null;

      if (owner.Groups.IndexOf(this) >= 0)
        return owner;

      this.Owner = null; // removed since
      return null;
    }
  }

  private void Set(ref string field, string value, bool layout) {
    if (field == value)
      return;

    field = value;
    this.AttachedOwner?.OnGroupChanged(this, layout, collapsedStateChanged: false);
  }

  private void Set(ref int field, int value) {
    if (field == value)
      return;

    field = value;
    this.AttachedOwner?.OnGroupChanged(this, layout: false, collapsedStateChanged: false);
  }
}
