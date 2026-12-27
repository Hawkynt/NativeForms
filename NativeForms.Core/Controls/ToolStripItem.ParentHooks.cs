namespace Hawkynt.NativeForms;

// The notifications an item hears from the strip it is on, as WinForms raises them: a change of the strip's
// Enabled, BackColor, ForeColor, RightToLeft or Font reaches each item, which passes it on as its own change
// where it inherits that setting. Overriding these is how a derived item reacts to its strip.
public abstract partial class ToolStripItem {
  /// <summary>Called after <see cref="Font"/> changed, or the strip's font changed while the item inherits it.</summary>
  protected virtual void OnFontChanged(EventArgs e) { }

  /// <summary>Called when the strip's <see cref="Control.Enabled"/> changed; raises <see cref="EnabledChanged"/>.</summary>
  protected virtual void OnParentEnabledChanged(EventArgs e) => this.OnEnabledChanged(EventArgs.Empty);

  /// <summary>Called when the strip's background colour changed; raises <see cref="BackColorChanged"/> while the item has none of its own.</summary>
  protected virtual void OnParentBackColorChanged(EventArgs e) {
    if (this.BackColor.IsEmpty)
      this.OnBackColorChanged(e);
  }

  /// <summary>Called when the strip's text colour changed; raises <see cref="ForeColorChanged"/> while the item has none of its own.</summary>
  protected virtual void OnParentForeColorChanged(EventArgs e) {
    if (this.ForeColor.IsEmpty)
      this.OnForeColorChanged(e);
  }

  /// <summary>Called when the strip's text direction changed; raises <see cref="RightToLeftChanged"/> while the item inherits it.</summary>
  protected virtual void OnParentRightToLeftChanged(EventArgs e) {
    if (this.RightToLeft == RightToLeft.Inherit)
      this.OnRightToLeftChanged(e);
  }

  /// <summary>Called when the strip's font changed; calls <see cref="OnFontChanged"/> while the item has no font of its own.</summary>
  protected virtual void OnOwnerFontChanged(EventArgs e) {
    if (this.Font is null)
      this.OnFontChanged(e);
  }

  /// <summary>The renderer that paints the item: its strip's, or <see cref="ToolStripManager.Renderer"/> off a strip.</summary>
  protected internal ToolStripRenderer Renderer => (this.Owner as ToolStripBase)?.Renderer ?? ToolStripManager.Renderer;

  internal void RaiseParentEnabledChanged() => this.OnParentEnabledChanged(EventArgs.Empty);
  internal void RaiseParentBackColorChanged() => this.OnParentBackColorChanged(EventArgs.Empty);
  internal void RaiseParentForeColorChanged() => this.OnParentForeColorChanged(EventArgs.Empty);
  internal void RaiseParentRightToLeftChanged() => this.OnParentRightToLeftChanged(EventArgs.Empty);
  internal void RaiseOwnerFontChanged() => this.OnOwnerFontChanged(EventArgs.Empty);
}
