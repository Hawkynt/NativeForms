namespace Hawkynt.NativeForms;

/// <summary>
/// Arranges a container's children — the Windows Forms extension point a container exposes through
/// <see cref="Control.LayoutEngine"/>. Every NativeForms container lays out with its own built-in engine (dock and
/// anchor, the flow, the grid …); a subclass that overrides <see cref="Control.LayoutEngine"/> with its own engine
/// takes over: <see cref="Control.PerformLayout()"/> then hands the pass to <see cref="Layout"/> instead.
/// </summary>
public abstract class LayoutEngine {
  /// <summary>
  /// Called as <paramref name="child"/> joins a container that uses this engine (through
  /// <see cref="Control.InitLayout"/>), before the container lays out. The base does nothing.
  /// </summary>
  /// <param name="child">The control that joined.</param>
  /// <param name="specified">The bounds the engine should take as given; a join gives all of them.</param>
  public virtual void InitLayout(object child, BoundsSpecified specified) { }

  /// <summary>
  /// Arranges the children of <paramref name="container"/>. The base arranges nothing.
  /// </summary>
  /// <param name="container">The container to lay out, a <see cref="Control"/>.</param>
  /// <param name="layoutEventArgs">What changed: the affected control and property.</param>
  /// <returns>Whether the container's own parent should lay out again, because the container's preferred size changed.</returns>
  public virtual bool Layout(object container, LayoutEventArgs layoutEventArgs) => false;
}

/// <summary>The engine every NativeForms container reports by default: its own layout pass.</summary>
internal sealed class BuiltInLayoutEngine : LayoutEngine {
  /// <summary>The one instance; a container whose engine is this one runs its pass directly.</summary>
  public static readonly BuiltInLayoutEngine Instance = new();

  private BuiltInLayoutEngine() { }

  /// <inheritdoc/>
  public override bool Layout(object container, LayoutEventArgs layoutEventArgs) {
    ArgumentNullException.ThrowIfNull(container);
    ((Control)container).RunBuiltInLayout();
    return false;
  }
}
