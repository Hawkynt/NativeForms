using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design;

/// <summary>One entry of the document outline: a component and the controls it contains.</summary>
/// <param name="Name">The component's name (<see cref="DesignDocument.RootName"/> for the form).</param>
/// <param name="Text">What the outline shows: <c>button1 : Button</c>, or the type's name for the form.</param>
/// <param name="Children">The contained controls, in <c>Controls.Add</c> order.</param>
public sealed record DesignOutlineNode(string Name, string Text, IReadOnlyList<DesignOutlineNode> Children);

/// <summary>
/// The document outline without its display: the component tree of the designed form, and moving a
/// control into another container (drag-reparenting) as one command on the surface's history.
/// </summary>
/// <example>
/// <code>
/// var outline = new DesignOutline(surface);
/// if (outline.CanReparent("button1", "panel1"))
///   outline.Reparent("button1", "panel1");   // this.panel1.Controls.Add(this.button1);
/// </code>
/// </example>
public sealed class DesignOutline {
  /// <summary>Outlines a surface's document.</summary>
  public DesignOutline(DesignSurface surface) {
    ArgumentNullException.ThrowIfNull(surface);
    this.Surface = surface;
  }

  /// <summary>The surface whose document is outlined.</summary>
  public DesignSurface Surface { get; }

  /// <summary>The form and the controls in it, nested as they are contained.</summary>
  public DesignOutlineNode Root {
    get {
      var document = this.Surface.History.Document;
      return Node(document.RootComponent, document.Header.Name);
    }
  }

  /// <summary>The components outside the form's control tree (timers, dialogs, unparented controls), in creation order.</summary>
  public IReadOnlyList<DesignOutlineNode> Tray
    => [.. this.Surface.History.Document.Components.Where(c => c.Parent is null).Select(c => Node(c, null))];

  /// <summary>
  /// Whether a control can be moved into a container: both exist, the target accepts controls (the form,
  /// a panel or a group box), the control is shown on the form, and the target is neither the control
  /// nor inside it.
  /// </summary>
  public bool CanReparent(string name, string parent) {
    ArgumentNullException.ThrowIfNull(name);
    ArgumentNullException.ThrowIfNull(parent);
    return CanReparentIn(this.Surface.History.Document, this.Surface.Scene, name, parent);
  }

  internal static bool CanReparentIn(DesignDocument document, DesignScene scene, string name, string parent) {
    if (name == DesignDocument.RootName || document.FindComponent(name) is null || document.FindComponent(parent) is null)
      return false;

    if (!scene.Contains(name) || !scene.IsContainer(parent))
      return false;

    for (var p = document.FindComponent(parent); p is not null; p = p.Parent)
      if (p.Name == name)
        return false;

    return true;
  }

  /// <summary>Moves a control into a container, keeping its location, as one undo step; the control stays selected.</summary>
  /// <returns>Whether it moved; <see langword="false"/> when <see cref="CanReparent"/> refuses or it already is there.</returns>
  public bool Reparent(string name, string parent) {
    if (!this.CanReparent(name, parent))
      return false;

    var result = this.Surface.Commands.Execute("component.reparent", new JsonObject { ["component"] = name, ["parent"] = parent });
    if (!result.Changed)
      return false;

    this.Surface.Selection.Set(name);
    return true;
  }

  private static DesignOutlineNode Node(DesignComponent component, string? text)
    => new(component.Name, text ?? $"{component.Name} : {SimpleName(component.TypeName)}", [.. component.Children.Select(c => Node(c, null))]);

  private static string SimpleName(string typeName) => typeName[(typeName.LastIndexOf('.') + 1)..];
}
