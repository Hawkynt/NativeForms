using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The tab order of a designed form: which components take part, the reading order the automatic pass
/// gives them (rows by vertical overlap, then left to right, right to left on a right-to-left
/// container; containers as units with their own order inside), and the nested numbers the manual
/// overlay shows (<c>2.1</c>: the second child of the container whose TabIndex is 2).
/// </summary>
public static class DesignTabOrder {
  /// <summary>
  /// Whether a shown component takes part in the tab order: a control that is a tab stop, a label (it
  /// forwards its access key to the control after it), a radio button (Tab reaches its group through the
  /// checked one, or the first, and the arrows walk the rest in this order), or a container holding any
  /// of these.
  /// </summary>
  public static bool TakesPart(DesignScene scene, string name) {
    ArgumentNullException.ThrowIfNull(scene);
    ArgumentNullException.ThrowIfNull(name);
    if (name == DesignDocument.RootName || scene.Find(name) is not { } control)
      return false;

    return control is Label or RadioButton || control.TabStop || scene.ChildrenOf(name).Any(c => TakesPart(scene, c));
  }

  /// <summary>Whether a container lays its children out right to left: its own <c>RightToLeft</c>, inherited from its parents.</summary>
  public static bool IsRightToLeft(DesignScene scene, string container) {
    ArgumentNullException.ThrowIfNull(scene);
    for (Control? c = container == DesignDocument.RootName ? scene.Root : scene.Find(container); c is not null; c = c.Parent)
      switch (c.RightToLeft) {
        case RightToLeft.Yes:
          return true;
        case RightToLeft.No:
          return false;
      }

    return false;
  }

  /// <summary>The components of a container that take part, in reading order: rows by vertical overlap, then by the reading direction.</summary>
  public static IReadOnlyList<string> ReadingOrder(DesignScene scene, string container) {
    ArgumentNullException.ThrowIfNull(scene);
    ArgumentNullException.ThrowIfNull(container);
    // Order siblings by their authored positions. BoundsOf already includes the peer's RTL
    // reflection, so sorting those rectangles by direction here would reverse each row twice.
    var items = scene.ChildrenOf(container).Where(c => TakesPart(scene, c)).Select(c => (Name: c, Bounds: scene.Find(c)!.Bounds)).OrderBy(i => i.Bounds.Top).ThenBy(i => i.Bounds.Left).ToList();
    var rightToLeft = IsRightToLeft(scene, container);
    List<string> order = [];
    var rest = items;
    while (rest.Count > 0) {
      // A row is everything that overlaps the topmost item's band by at least half the smaller height.
      var band = rest[0].Bounds;
      var row = rest.Where(i => Overlap(band, i.Bounds) * 2 >= Math.Max(1, Math.Min(band.Height, i.Bounds.Height))).ToList();
      if (row.Count == 0)
        row = [rest[0]];

      order.AddRange((rightToLeft ? row.OrderByDescending(i => i.Bounds.Right) : row.OrderBy(i => i.Bounds.Left)).Select(i => i.Name));
      rest = [.. rest.Except(row)];
    }

    return order;

    static int Overlap(Rectangle a, Rectangle b) => Math.Max(0, Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top));
  }

  /// <summary>
  /// The automatic tab order: the <c>TabIndex</c> of every component that takes part, numbered in
  /// reading order within its container, the containers' contents too.
  /// </summary>
  /// <param name="scene">The form.</param>
  /// <param name="container">The container to start in; the form by default.</param>
  public static IReadOnlyDictionary<string, int> Automatic(DesignScene scene, string container = DesignDocument.RootName) {
    ArgumentNullException.ThrowIfNull(scene);
    Dictionary<string, int> plan = new(StringComparer.Ordinal);
    Fill(scene, container, plan);
    return plan;
  }

  /// <summary>
  /// The semi-automatic pass: the components of <paramref name="name"/>'s container up to and including
  /// it keep their order, the rest follow it in reading order and are renumbered (their contents too).
  /// </summary>
  public static IReadOnlyDictionary<string, int> AutomaticAfter(DesignScene scene, string name) {
    ArgumentNullException.ThrowIfNull(scene);
    ArgumentNullException.ThrowIfNull(name);
    var container = scene.ParentOf(name) ?? DesignDocument.RootName;
    var siblings = scene.ChildrenOf(container).Where(c => TakesPart(scene, c)).ToList();
    if (!siblings.Contains(name))
      return Automatic(scene, container);

    var current = siblings.OrderBy(c => scene.Find(c)!.TabIndex).ThenBy(c => siblings.IndexOf(c)).ToList();
    var kept = current.Take(current.IndexOf(name) + 1).ToList();
    var order = kept.Concat(ReadingOrder(scene, container).Where(c => !kept.Contains(c))).ToList();
    Dictionary<string, int> plan = new(StringComparer.Ordinal);
    for (var i = 0; i < order.Count; ++i) {
      plan[order[i]] = i;
      if (!kept.Contains(order[i]))
        Fill(scene, order[i], plan);
    }

    return plan;
  }

  /// <summary>
  /// The order after a click in the manual overlay: in the clicked component's container the components
  /// clicked so far come first, in click order, then the others in their current order.
  /// </summary>
  /// <param name="scene">The form.</param>
  /// <param name="clicks">The components clicked since the overlay opened, oldest first.</param>
  /// <param name="container">The container to renumber.</param>
  public static IReadOnlyDictionary<string, int> Clicked(DesignScene scene, IReadOnlyList<string> clicks, string container) {
    ArgumentNullException.ThrowIfNull(scene);
    ArgumentNullException.ThrowIfNull(clicks);
    var siblings = scene.ChildrenOf(container).Where(c => TakesPart(scene, c)).ToList();
    var clicked = clicks.Where(siblings.Contains).Distinct(StringComparer.Ordinal).ToList();
    var others = siblings.Where(c => !clicked.Contains(c)).OrderBy(c => scene.Find(c)!.TabIndex).ThenBy(c => siblings.IndexOf(c));
    Dictionary<string, int> plan = new(StringComparer.Ordinal);
    var i = 0;
    foreach (var name in clicked.Concat(others))
      plan[name] = i++;

    return plan;
  }

  /// <summary>The nested number the overlay shows: the <c>TabIndex</c> of the component and of each containing component, outermost first (<c>2.1</c>).</summary>
  public static string Number(DesignScene scene, string name) {
    ArgumentNullException.ThrowIfNull(scene);
    List<string> parts = [];
    for (var current = name; current is not null && current != DesignDocument.RootName; current = scene.ParentOf(current))
      if (scene.Find(current) is { } control)
        parts.Insert(0, control.TabIndex.ToString(CultureInfo.InvariantCulture));

    return string.Join('.', parts);
  }

  /// <summary>Every component that takes part, containers before their contents, in reading order.</summary>
  public static IEnumerable<string> All(DesignScene scene, string container = DesignDocument.RootName) {
    ArgumentNullException.ThrowIfNull(scene);
    foreach (var name in ReadingOrder(scene, container)) {
      yield return name;
      foreach (var inner in All(scene, name))
        yield return inner;
    }
  }

  private static void Fill(DesignScene scene, string container, Dictionary<string, int> plan) {
    var order = ReadingOrder(scene, container);
    for (var i = 0; i < order.Count; ++i) {
      plan[order[i]] = i;
      Fill(scene, order[i], plan);
    }
  }
}
