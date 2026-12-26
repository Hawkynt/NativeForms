using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The rest of Windows Forms' renderer shape (#761): the menu, label and status parts with their Draw…/OnRender…
// pairs, a Render… event per part raised after the part is painted, the Initialize hooks a strip calls when the
// renderer takes it over, and the arrow offsets.
public abstract partial class ToolStripRenderer {
  private static readonly object _renderToolStripBackgroundEvent = new();
  private static readonly object _renderToolStripBorderEvent = new();
  private static readonly object _renderGripEvent = new();
  private static readonly object _renderButtonBackgroundEvent = new();
  private static readonly object _renderDropDownButtonBackgroundEvent = new();
  private static readonly object _renderSplitButtonBackgroundEvent = new();
  private static readonly object _renderOverflowButtonBackgroundEvent = new();
  private static readonly object _renderItemBackgroundEvent = new();
  private static readonly object _renderItemImageEvent = new();
  private static readonly object _renderItemTextEvent = new();
  private static readonly object _renderSeparatorEvent = new();
  private static readonly object _renderArrowEvent = new();
  private static readonly object _renderMenuItemBackgroundEvent = new();
  private static readonly object _renderImageMarginEvent = new();
  private static readonly object _renderItemCheckEvent = new();
  private static readonly object _renderLabelBackgroundEvent = new();
  private static readonly object _renderToolStripStatusLabelBackgroundEvent = new();
  private static readonly object _renderStatusStripSizingGripEvent = new();

  /// <summary>The handlers of the Render… events, made on the first subscription.</summary>
  private SparseEventList? _events;

  /// <summary>How far the arrow's tip sits from its box's centre, across (<see cref="Offset2X"/>) and along
  /// (<see cref="Offset2Y"/>) the way it points; two pixels, as in Windows Forms at 96 dpi.</summary>
  protected static int Offset2X = 2;

  /// <inheritdoc cref="Offset2X"/>
  protected static int Offset2Y = 2;

  /// <summary>Keeps the arrow offsets: a NativeForms renderer paints in device-independent pixels, which the
  /// backend scales, so there is nothing to scale here.</summary>
  protected static void ScaleArrowOffsetsIfNeeded() { }

  /// <inheritdoc cref="ScaleArrowOffsetsIfNeeded()"/>
  protected static void ScaleArrowOffsetsIfNeeded(int dpi) { }

  /// <summary>Called when the renderer takes <paramref name="toolStrip"/> over: assigned to it, or the strip
  /// realized with it. Set strip-wide defaults here (a back colour, the grip margin); the base does nothing.</summary>
  /// <remarks>Only a <see cref="ToolStrip"/> calls it; <see cref="MenuStrip"/> and <see cref="StatusStrip"/> are
  /// strips of their own in NativeForms, not tool strips, and give only their items to <see cref="InitializeItem"/>.</remarks>
  protected internal virtual void Initialize(ToolStrip toolStrip) { }

  /// <summary>Called for each item of a strip the renderer takes over, and for every item added to it after; the
  /// base does nothing.</summary>
  protected internal virtual void InitializeItem(ToolStripItem item) { }

  /// <summary>Paints the background of a menu item.</summary>
  public void DrawMenuItemBackground(ToolStripItemRenderEventArgs e) {
    this.OnRenderMenuItemBackground(e);
    this.Raise(_renderMenuItemBackgroundEvent, e);
  }

  /// <summary>Paints the image margin of a drop-down menu, the column its icons and check marks stand in.</summary>
  public void DrawImageMargin(ToolStripRenderEventArgs e) {
    this.OnRenderImageMargin(e);
    this.Raise(_renderImageMarginEvent, e);
  }

  /// <summary>Paints the check mark of a checked menu item.</summary>
  public void DrawItemCheck(ToolStripItemImageRenderEventArgs e) {
    this.OnRenderItemCheck(e);
    this.Raise(_renderItemCheckEvent, e);
  }

  /// <summary>Paints the background of a label.</summary>
  public void DrawLabelBackground(ToolStripItemRenderEventArgs e) {
    this.OnRenderLabelBackground(e);
    this.Raise(_renderLabelBackgroundEvent, e);
  }

  /// <summary>Paints the background of a status strip's label (panel).</summary>
  public void DrawToolStripStatusLabelBackground(ToolStripItemRenderEventArgs e) {
    this.OnRenderToolStripStatusLabelBackground(e);
    this.Raise(_renderToolStripStatusLabelBackgroundEvent, e);
  }

  /// <summary>Paints a status strip's sizing grip.</summary>
  public void DrawStatusStripSizingGrip(ToolStripRenderEventArgs e) {
    this.OnRenderStatusStripSizingGrip(e);
    this.Raise(_renderStatusStripSizingGripEvent, e);
  }

  /// <summary>Fills a hot (or open) menu item with the theme's selection colour.</summary>
  protected virtual void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
    if (e.Pressed || (e.Selected && e.Enabled))
      GlyphRenderer.FillSelection(e.Graphics, e.Theme, e.ItemBounds);
  }

  /// <summary>Paints nothing: the image margin has the menu's own background.</summary>
  protected virtual void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

  /// <summary>Paints the check mark of the item centred in its box: the two-stroke tick, the bar of a mixed item
  /// or the bullet of a radio item, in the item's text colour.</summary>
  protected virtual void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
    var box = e.ImageRectangle;
    var color = e.Item is { Enabled: false } ? e.Theme.DisabledText
        : e.Selected ? e.Theme.SelectionText
        : e.Theme.ControlText;
    switch (e.Item) {
      case ToolStripMenuItem { CheckState: CheckState.Indeterminate }:
        PaintMixedMark(e.Graphics, color, box.X, box.Y, box.Width, box.Height);
        break;
      case ToolStripMenuItem { CheckedGroup: not null }:
        PaintRadioMark(e.Graphics, color, box.X, box.Y, box.Width, box.Height);
        break;
      default:
        PaintCheckMark(e.Graphics, color, box.X, box.Y, box.Width, box.Height);
        break;
    }
  }

  /// <summary>Paints nothing: a label shows its own <see cref="ToolStripItem.BackColor"/> through
  /// <see cref="OnRenderItemBackground"/>.</summary>
  protected virtual void OnRenderLabelBackground(ToolStripItemRenderEventArgs e) { }

  /// <summary>Fills a status label with its own <see cref="ToolStripItem.BackColor"/>, when it has one.</summary>
  protected virtual void OnRenderToolStripStatusLabelBackground(ToolStripItemRenderEventArgs e) {
    if (e.Item is { BackColor: { IsEmpty: false } color })
      e.Graphics.FillRectangle(color, e.ItemBounds);
  }

  /// <summary>Paints the diagonal dot grip in the bottom-right corner of <see cref="ToolStripRenderEventArgs.AffectedBounds"/>:
  /// three rows of 2×2 dots, the shortest innermost.</summary>
  protected virtual void OnRenderStatusStripSizingGrip(ToolStripRenderEventArgs e) {
    var b = e.AffectedBounds;
    for (var row = 0; row < 3; ++row)
      for (var dot = 0; dot <= row; ++dot)
        e.Graphics.FillRectangle(e.Theme.DisabledText, new(b.Right - 3 - (row * 4) + (dot * 4), b.Bottom - 3 - (dot * 4), 2, 2));
  }

  /// <summary>Raised after <see cref="DrawToolStripBackground"/> painted.</summary>
  public event EventHandler<ToolStripRenderEventArgs>? RenderToolStripBackground {
    add => this.Add(_renderToolStripBackgroundEvent, value);
    remove => _events?.Remove(_renderToolStripBackgroundEvent, value);
  }

  /// <summary>Raised after <see cref="DrawToolStripBorder"/> painted.</summary>
  public event EventHandler<ToolStripRenderEventArgs>? RenderToolStripBorder {
    add => this.Add(_renderToolStripBorderEvent, value);
    remove => _events?.Remove(_renderToolStripBorderEvent, value);
  }

  /// <summary>Raised after <see cref="DrawGrip"/> painted.</summary>
  public event EventHandler<ToolStripGripRenderEventArgs>? RenderGrip {
    add => this.Add(_renderGripEvent, value);
    remove => _events?.Remove(_renderGripEvent, value);
  }

  /// <summary>Raised after <see cref="DrawButtonBackground"/> painted.</summary>
  public event EventHandler<ToolStripItemRenderEventArgs>? RenderButtonBackground {
    add => this.Add(_renderButtonBackgroundEvent, value);
    remove => _events?.Remove(_renderButtonBackgroundEvent, value);
  }

  /// <summary>Raised after <see cref="DrawDropDownButtonBackground"/> painted.</summary>
  public event EventHandler<ToolStripItemRenderEventArgs>? RenderDropDownButtonBackground {
    add => this.Add(_renderDropDownButtonBackgroundEvent, value);
    remove => _events?.Remove(_renderDropDownButtonBackgroundEvent, value);
  }

  /// <summary>Raised after <see cref="DrawSplitButton"/> painted.</summary>
  public event EventHandler<ToolStripItemRenderEventArgs>? RenderSplitButtonBackground {
    add => this.Add(_renderSplitButtonBackgroundEvent, value);
    remove => _events?.Remove(_renderSplitButtonBackgroundEvent, value);
  }

  /// <summary>Raised after <see cref="DrawOverflowButtonBackground"/> painted.</summary>
  public event EventHandler<ToolStripItemRenderEventArgs>? RenderOverflowButtonBackground {
    add => this.Add(_renderOverflowButtonBackgroundEvent, value);
    remove => _events?.Remove(_renderOverflowButtonBackgroundEvent, value);
  }

  /// <summary>Raised after <see cref="DrawItemBackground"/> painted.</summary>
  public event EventHandler<ToolStripItemRenderEventArgs>? RenderItemBackground {
    add => this.Add(_renderItemBackgroundEvent, value);
    remove => _events?.Remove(_renderItemBackgroundEvent, value);
  }

  /// <summary>Raised after <see cref="DrawItemImage"/> painted.</summary>
  public event EventHandler<ToolStripItemImageRenderEventArgs>? RenderItemImage {
    add => this.Add(_renderItemImageEvent, value);
    remove => _events?.Remove(_renderItemImageEvent, value);
  }

  /// <summary>Raised after <see cref="DrawItemText"/> painted.</summary>
  public event EventHandler<ToolStripItemTextRenderEventArgs>? RenderItemText {
    add => this.Add(_renderItemTextEvent, value);
    remove => _events?.Remove(_renderItemTextEvent, value);
  }

  /// <summary>Raised after <see cref="DrawSeparator"/> painted.</summary>
  public event EventHandler<ToolStripSeparatorRenderEventArgs>? RenderSeparator {
    add => this.Add(_renderSeparatorEvent, value);
    remove => _events?.Remove(_renderSeparatorEvent, value);
  }

  /// <summary>Raised after <see cref="DrawArrow"/> painted.</summary>
  public event EventHandler<ToolStripArrowRenderEventArgs>? RenderArrow {
    add => this.Add(_renderArrowEvent, value);
    remove => _events?.Remove(_renderArrowEvent, value);
  }

  /// <summary>Raised after <see cref="DrawMenuItemBackground"/> painted.</summary>
  public event EventHandler<ToolStripItemRenderEventArgs>? RenderMenuItemBackground {
    add => this.Add(_renderMenuItemBackgroundEvent, value);
    remove => _events?.Remove(_renderMenuItemBackgroundEvent, value);
  }

  /// <summary>Raised after <see cref="DrawImageMargin"/> painted.</summary>
  public event EventHandler<ToolStripRenderEventArgs>? RenderImageMargin {
    add => this.Add(_renderImageMarginEvent, value);
    remove => _events?.Remove(_renderImageMarginEvent, value);
  }

  /// <summary>Raised after <see cref="DrawItemCheck"/> painted.</summary>
  public event EventHandler<ToolStripItemImageRenderEventArgs>? RenderItemCheck {
    add => this.Add(_renderItemCheckEvent, value);
    remove => _events?.Remove(_renderItemCheckEvent, value);
  }

  /// <summary>Raised after <see cref="DrawLabelBackground"/> painted.</summary>
  public event EventHandler<ToolStripItemRenderEventArgs>? RenderLabelBackground {
    add => this.Add(_renderLabelBackgroundEvent, value);
    remove => _events?.Remove(_renderLabelBackgroundEvent, value);
  }

  /// <summary>Raised after <see cref="DrawToolStripStatusLabelBackground"/> painted.</summary>
  public event EventHandler<ToolStripItemRenderEventArgs>? RenderToolStripStatusLabelBackground {
    add => this.Add(_renderToolStripStatusLabelBackgroundEvent, value);
    remove => _events?.Remove(_renderToolStripStatusLabelBackgroundEvent, value);
  }

  /// <summary>Raised after <see cref="DrawStatusStripSizingGrip"/> painted.</summary>
  public event EventHandler<ToolStripRenderEventArgs>? RenderStatusStripSizingGrip {
    add => this.Add(_renderStatusStripSizingGripEvent, value);
    remove => _events?.Remove(_renderStatusStripSizingGripEvent, value);
  }

  private void Add(object key, Delegate? handler) => (_events ??= new()).Add(key, handler);

  /// <summary>Raises the Render… event under <paramref name="key"/>, when somebody listens.</summary>
  private void Raise<TArgs>(object key, TArgs e) where TArgs : EventArgs {
    if (_events?[key] is EventHandler<TArgs> handler)
      handler(this, e);
  }
}
