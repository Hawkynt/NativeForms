using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The box a design surface shows for a component it cannot show as itself: a type no catalog knows, or a
/// user control that would contain itself. A framed rectangle labelled with the type name (and why), at the
/// component's written location and size.
/// </summary>
/// <param name="typeName">The type as written in the document.</param>
/// <param name="message">Why it is a box, shown after the type name; <see langword="null"/> for an unknown type.</param>
public sealed class DesignPlaceholder(string typeName, string? message = null) : OwnerDrawnControl {
  /// <summary>The type as written in the document.</summary>
  public string TypeName { get; } = typeName;

  /// <summary>Why it is a box (<c>contains itself</c>), or <see langword="null"/> for an unknown type.</summary>
  public string? Message { get; } = message;

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var theme = this.Theme;
    var bounds = new System.Drawing.Rectangle(0, 0, this.Width, this.Height);
    e.Graphics.FillRectangle(theme.ControlBackground, bounds);
    e.Graphics.DrawRectangle(theme.Border, new(0, 0, Math.Max(0, this.Width - 1), Math.Max(0, this.Height - 1)));
    var text = this.Message is null ? this.TypeName : $"{this.TypeName}: {this.Message}";
    e.Graphics.DrawText(text, theme.DefaultFont, theme.DisabledText, bounds, ContentAlignment.MiddleCenter);
  }
}
