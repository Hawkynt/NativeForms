namespace Hawkynt.NativeForms.Diagrams.WinForms;

/// <summary>
/// A list of diagram elements that belongs to no diagram, for code that creates or derives from the original's
/// collections (<c>DiagramNodeCollection</c>, <c>DiagramEdgeCollection</c>, …). As there, <paramref name="owner"/>
/// repaints when the list changes but does not show it: it shows its own collections. An element in the list stays with
/// the diagram it is in.
/// </summary>
/// <param name="owner">The diagram to repaint, or <see langword="null"/>.</param>
/// <typeparam name="T">The kind of element.</typeparam>
public class DiagramList<T>(DiagramControl? owner) : DiagramCollection<T> where T : notnull {
  private protected sealed override void Hand(T item, DiagramControl? owner) { }

  private protected sealed override void OnChanged() => owner?.Invalidate();
}
