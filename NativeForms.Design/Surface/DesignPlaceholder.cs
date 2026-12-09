using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The box a design surface shows for a component whose type no catalog knows: a framed rectangle
/// labelled with the type name, at the component's written location and size.
/// </summary>
/// <param name="typeName">The type as written in the document.</param>
public sealed class DesignPlaceholder(string typeName) : OwnerDrawnControl {
  /// <summary>The type as written in the document.</summary>
  public string TypeName { get; } = typeName;

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var theme = this.Theme;
    var bounds = new System.Drawing.Rectangle(0, 0, this.Width, this.Height);
    e.Graphics.FillRectangle(theme.ControlBackground, bounds);
    e.Graphics.DrawRectangle(theme.Border, new(0, 0, Math.Max(0, this.Width - 1), Math.Max(0, this.Height - 1)));
    e.Graphics.DrawText(this.TypeName, theme.DefaultFont, theme.DisabledText, bounds, ContentAlignment.MiddleCenter);
  }
}
