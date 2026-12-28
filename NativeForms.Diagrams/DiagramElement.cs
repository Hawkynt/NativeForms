using System.Collections.ObjectModel;

namespace Hawkynt.NativeForms.Diagrams;

/// <summary>
/// One part of a diagram's data: a node, an edge, a link. An element in one of the collections of a
/// <see cref="DiagramControl"/> tells it when a property changes, and the control lays out again.
/// </summary>
public abstract class DiagramElement {
  private protected DiagramElement() { }

  /// <summary>Data of the caller's own; the control does not look at it.</summary>
  public object? Tag { get; set; }

  /// <summary>The control the element is shown by, or <see langword="null"/>.</summary>
  internal DiagramControl? Owner { get; private set; }

  internal virtual void Attach(DiagramControl? owner) => this.Owner = owner;

  /// <summary>What a hit test calls the element.</summary>
  internal virtual DiagramHitTestElement Kind => DiagramHitTestElement.Node;

  /// <summary>What the tip over the element says; <see langword="null"/> shows none.</summary>
  internal virtual string? Describe() => null;

  private protected void Set<T>(ref T field, T value) {
    if (EqualityComparer<T>.Default.Equals(field, value))
      return;

    field = value;
    this.Owner?.ModelChanged();
  }
}

/// <summary>The elements of one kind in a diagram, in the order they were added.</summary>
/// <typeparam name="T">The kind of element.</typeparam>
public class DiagramCollection<T> : Collection<T> where T : notnull {
  private DiagramControl? _owner;

  internal DiagramCollection(DiagramControl? owner = null) => _owner = owner;

  /// <summary>Adds several elements; the diagram lays out once.</summary>
  public void AddRange(params IEnumerable<T> items) {
    ArgumentNullException.ThrowIfNull(items);
    foreach (var item in items)
      this.Add(item);
  }

  internal void Attach(DiagramControl? owner) {
    _owner = owner;
    foreach (var item in this)
      this.Hand(item, owner);
  }

  /// <summary>Tells an element which control shows it. A list that belongs to none overrides this and <see cref="OnChanged"/>.</summary>
  private protected virtual void Hand(T item, DiagramControl? owner) => (item as DiagramElement)?.Attach(owner);

  private protected virtual void OnChanged() => _owner?.ModelChanged();

  /// <inheritdoc/>
  protected override void InsertItem(int index, T item) {
    ArgumentNullException.ThrowIfNull(item);
    base.InsertItem(index, item);
    this.Hand(item, _owner);
    this.OnChanged();
  }

  /// <inheritdoc/>
  protected override void SetItem(int index, T item) {
    ArgumentNullException.ThrowIfNull(item);
    this.Hand(this[index], null);
    base.SetItem(index, item);
    this.Hand(item, _owner);
    this.OnChanged();
  }

  /// <inheritdoc/>
  protected override void RemoveItem(int index) {
    this.Hand(this[index], null);
    base.RemoveItem(index);
    this.OnChanged();
  }

  /// <inheritdoc/>
  protected override void ClearItems() {
    if (this.Count == 0)
      return;

    foreach (var item in this)
      this.Hand(item, null);
    base.ClearItems();
    this.OnChanged();
  }
}
