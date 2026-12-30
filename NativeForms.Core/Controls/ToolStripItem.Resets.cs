using System.Drawing;

namespace Hawkynt.NativeForms;

// The WinForms item members converted code calls that sit around the settings rather than in them: the Reset…
// methods, the default margin and padding a derived item may change, the parent and selection queries and the
// hooks for a parent change and for a click that should keep the menu open.
public abstract partial class ToolStripItem {
  /// <summary>The <see cref="Margin"/> an item has until one is set: none, as the button padding already spaces a strip, or
  /// the one of Windows Forms on a strip whose <see cref="ToolStripBase.ChildSpacing"/> says so.</summary>
  protected virtual Padding DefaultMargin
      => this.Owner is ToolStripBase { ChildSpacing: ContainerSpacing.WindowsForms } strip ? this.WindowsFormsMargin(strip is StatusStrip) : default;

  /// <summary>The margin Windows Forms starts this kind of item with, on a status strip or another strip.</summary>
  private protected virtual Padding WindowsFormsMargin(bool status) => status ? new(0, 2, 0, 0) : new(0, 1, 0, 2);

  /// <summary>The <see cref="Padding"/> an item has until one is set: none.</summary>
  protected virtual Padding DefaultPadding => default;

  /// <summary>Whether the item can take the highlight; a separator and a label that is not a link cannot.</summary>
  public virtual bool CanSelect => true;

  /// <summary>Whether a click on the item in a drop-down closes the menu; override to keep it open (a check list, say).</summary>
  protected internal virtual bool DismissWhenClicked => true;

  /// <summary>Whether mnemonic underlines show: the strip's state; shown when the item is on none.</summary>
  protected internal virtual bool ShowKeyboardCues => this.Owner is not Control strip || strip.ShowKeyboardCues;

  /// <summary>The strip the item is on, or <see langword="null"/> in a drop-down or detached.</summary>
  protected internal ToolStripBase? Parent => this.LayoutStrip;

  /// <summary>The strip the item is on (<see cref="Parent"/>), or <see langword="null"/>.</summary>
  public ToolStripBase? GetCurrentParent() => this.Parent;

  /// <summary>Called when the item moves onto, off or between strips, before <see cref="OwnerChanged"/>.</summary>
  /// <param name="oldParent">The strip it was on, or <see langword="null"/>.</param>
  /// <param name="newParent">The strip it is on now, or <see langword="null"/>.</param>
  protected virtual void OnParentChanged(ToolStripBase? oldParent, ToolStripBase? newParent) { }

  /// <summary>Puts <see cref="BackColor"/> back to <see cref="Color.Empty"/>, the strip's background.</summary>
  public virtual void ResetBackColor() => this.BackColor = Color.Empty;

  /// <summary>Puts <see cref="ForeColor"/> back to <see cref="Color.Empty"/>, the theme's text colour.</summary>
  public virtual void ResetForeColor() => this.ForeColor = Color.Empty;

  /// <summary>Puts <see cref="Font"/> back to <see langword="null"/>, the theme's font.</summary>
  public virtual void ResetFont() => this.Font = null;

  /// <summary>Clears <see cref="Image"/>.</summary>
  public virtual void ResetImage() => this.Image = null;

  /// <summary>Puts <see cref="DisplayStyle"/> back to the item kind's default.</summary>
  public virtual void ResetDisplayStyle() {
    this.DisplayStyle = this.DefaultDisplayStyle;
    if (_settings is { } settings)
      settings.DisplayStyle = null;
  }

  /// <summary>Puts <see cref="Margin"/> back to <see cref="DefaultMargin"/>.</summary>
  public void ResetMargin() {
    if (_settings is not { Margin: not null } settings)
      return;

    var changed = settings.Margin != this.DefaultMargin;
    settings.Margin = null;
    if (changed)
      this.NotifyOwner();
  }

  /// <summary>Puts <see cref="Padding"/> back to <see cref="DefaultPadding"/>.</summary>
  public void ResetPadding() {
    if (_settings is not { Padding: not null } settings)
      return;

    var changed = settings.Padding != this.DefaultPadding;
    settings.Padding = null;
    if (changed)
      this.NotifyOwner();
  }

  /// <summary>Puts <see cref="RightToLeft"/> back to <see cref="NativeForms.RightToLeft.Inherit"/>.</summary>
  public virtual void ResetRightToLeft() => this.RightToLeft = RightToLeft.Inherit;

  /// <summary>Puts <see cref="TextDirection"/> back to <see cref="ToolStripTextDirection.Inherit"/>.</summary>
  public virtual void ResetTextDirection() => this.TextDirection = ToolStripTextDirection.Inherit;
}
