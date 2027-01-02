namespace Hawkynt.NativeForms.Diagrams.WinForms;

/// <summary>An object of the application a renderer drew: what the control hovers, clicks and selects for it. Its <see cref="DiagramElement.Tag"/> is the object.</summary>
internal sealed class DiagramArea : DiagramElement {
  internal static DiagramElement Of(object? subject) => subject as DiagramElement ?? new DiagramArea { Tag = subject };

  /// <inheritdoc/>
  public override string? ToString() => this.Tag?.ToString();
}

/// <summary>For code that raises the events of a diagram itself.</summary>
public static class FrameworkDiagramEvents {
  /// <summary>The arguments of <see cref="DiagramControl.ElementClicked"/> and <see cref="DiagramControl.ElementHovered"/> for any object.</summary>
  /// <param name="element">An element of the diagram, or an object of the application, which <c>e.Subject</c> returns.</param>
  /// <param name="bounds">What it covers in the control.</param>
  public static DiagramElementEventArgs ElementArgs(object? element, System.Drawing.RectangleF bounds) => new(DiagramArea.Of(element), System.Drawing.Rectangle.Round(bounds));
}
