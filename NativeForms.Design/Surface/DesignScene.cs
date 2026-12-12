using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The live picture of a design document: real NativeForms controls created through the catalog and
/// laid out by the toolkit's own Dock/Anchor engine, under a <see cref="Panel"/> that stands in for the
/// form's client area. Event handlers are never wired, so clicks, focus and timers do nothing here.
/// The scene is rebuilt from the document after every change; it holds no state of its own.
/// </summary>
/// <remarks>
/// Surface coordinates have their origin at the root's top-left corner. A type the catalog does not
/// know is shown as a <see cref="DesignPlaceholder"/> box. Components without a parent (timers, tool
/// tips, context menus) are not shown on the form; they are listed in <see cref="Tray"/>.
/// </remarks>
public sealed class DesignScene {
  /// <summary>The form's size when the document does not state one (the Windows Forms default client size).</summary>
  public static readonly Size DefaultRootSize = new(300, 300);

  private readonly Dictionary<string, Control> _controls = [];
  private readonly Dictionary<Control, string> _names = new(ReferenceEqualityComparer.Instance);
  private readonly List<DesignComponent> _tray = [];

  private DesignScene(Panel root) => this.Root = root;

  /// <summary>The stand-in for the form's client area; its children are the form's controls.</summary>
  public Panel Root { get; }

  /// <summary>The form's caption (its <c>Text</c>), for the host to show; empty when not set.</summary>
  public string RootText { get; private set; } = string.Empty;

  /// <summary>The non-visual components, in creation order, for the component tray.</summary>
  public IReadOnlyList<DesignComponent> Tray => _tray;

  /// <summary>Builds the scene of a document.</summary>
  /// <param name="document">The document to show.</param>
  /// <param name="catalog">Creates the controls and sets their properties.</param>
  public static DesignScene Build(DesignDocument document, DesignerCatalog catalog) {
    ArgumentNullException.ThrowIfNull(document);
    ArgumentNullException.ThrowIfNull(catalog);

    var scene = new DesignScene(new DesignRootPanel { Size = DefaultRootSize });
    scene._controls[DesignDocument.RootName] = scene.Root;
    scene._names[scene.Root] = DesignDocument.RootName;
    scene.ApplyRoot(document.RootComponent, catalog);

    foreach (var child in document.RootComponent.Children)
      scene.Root.Controls.Add(scene.BuildControl(child, catalog));

    foreach (var component in document.Components)
      if (component.Parent is null)
        scene._tray.Add(component);

    return scene;
  }

  /// <summary>The live control of a component (<see cref="DesignDocument.RootName"/> for the root), or <see langword="null"/>.</summary>
  public Control? Find(string name) => _controls.GetValueOrDefault(name);

  /// <summary>The component a live control shows, or <see langword="null"/> for a control that is part of another (a split container's panel).</summary>
  public string? NameOf(Control control) => _names.GetValueOrDefault(control);

  /// <summary>Whether a component is shown on the form.</summary>
  public bool Contains(string name) => _controls.ContainsKey(name);

  /// <summary>Whether a component accepts dropped controls: the form, panels (tab pages, flow and table panels) and group boxes.</summary>
  public bool IsContainer(string name)
    => name == DesignDocument.RootName || _controls.GetValueOrDefault(name) is Panel or GroupBox;

  /// <summary>The containing component of a shown one, or <see langword="null"/> for the root.</summary>
  public string? ParentOf(string name) {
    for (var c = _controls.GetValueOrDefault(name)?.Parent; c is not null; c = c.Parent)
      if (_names.TryGetValue(c, out var parent))
        return parent;

    return null;
  }

  /// <summary>The components shown directly inside a component, in <c>Controls</c> order.</summary>
  public IReadOnlyList<string> ChildrenOf(string name) {
    List<string> result = [];
    if (_controls.GetValueOrDefault(name) is { } control)
      this.CollectChildren(control, result);

    return result;
  }

  /// <summary>A component's bounds in surface coordinates; empty when it is not shown.</summary>
  public Rectangle BoundsOf(string name) {
    if (_controls.GetValueOrDefault(name) is not { } control)
      return Rectangle.Empty;

    return new(this.OriginOf(control), control.Size);
  }

  /// <summary>The surface position of a component's client origin, which its children's <c>Location</c> is relative to.</summary>
  public Point ClientOriginOf(string name)
    => _controls.GetValueOrDefault(name) is { } control ? this.OriginOf(control) : Point.Empty;

  /// <summary>The topmost, deepest component at a surface point; the root on its empty area, <see langword="null"/> outside.</summary>
  public string? HitTest(Point point) => this.HitTest(point, static (_, _) => true);

  /// <summary>The deepest container at a surface point that is not one of <paramref name="excluded"/> or inside one; the root on its empty area.</summary>
  public string? ContainerAt(Point point, IReadOnlyCollection<string>? excluded = null)
    => this.HitTest(point, (name, _) => this.IsContainer(name) && (excluded is null || !excluded.Contains(name)), descendInto: (name, _) => excluded is null || !excluded.Contains(name));

  private string? HitTest(Point point, Func<string, Control, bool> accept, Func<string, Control, bool>? descendInto = null) {
    var root = this.Root;
    if (!new Rectangle(Point.Empty, root.Size).Contains(point))
      return null;

    var found = DesignDocument.RootName;
    Visit(root, Point.Empty);
    return found;

    void Visit(Control parent, Point origin) {
      var children = parent.Controls;
      for (var i = children.Count - 1; i >= 0; --i) {
        var child = children[i];
        if (!child.Visible)
          continue;

        var bounds = child.Bounds;
        bounds.Offset(origin);
        if (!bounds.Contains(point))
          continue;

        if (_names.TryGetValue(child, out var name)) {
          if (descendInto is not null && !descendInto(name, child))
            return;
          if (accept(name, child))
            found = name;
        }

        Visit(child, bounds.Location);
        return;
      }
    }
  }

  private Point OriginOf(Control control) {
    var origin = Point.Empty;
    for (var c = control; c is not null && !ReferenceEquals(c, this.Root); c = c.Parent)
      origin.Offset(c.Location);

    return origin;
  }

  private void CollectChildren(Control control, List<string> result) {
    foreach (var child in control.Controls)
      if (_names.TryGetValue(child, out var name))
        result.Add(name);
      else
        this.CollectChildren(child, result);
  }

  private void ApplyRoot(DesignComponent root, DesignerCatalog catalog) {
    var panel = Resolve(catalog, "Panel");
    Size? clientSize = null, size = null;
    foreach (var property in root.Properties)
      switch (property.Name) {
        case "ClientSize" when TryConvert<Size>(property.Value, out var value):
          clientSize = value;
          break;
        case "Size" when TryConvert<Size>(property.Value, out var value):
          size = value;
          break;
        case "Text" when TryConvert<string>(property.Value, out var value):
          this.RootText = value;
          break;
        case "ClientSize" or "Size" or "Text":
          break;
        default:
          if (panel is not null)
            this.Apply(this.Root, panel, property);
          break;
      }

    if ((clientSize ?? size) is { } s)
      this.Root.Size = s;
  }

  private Control BuildControl(DesignComponent component, DesignerCatalog catalog) {
    var type = Resolve(catalog, component.TypeName);
    Control control = type?.CreateInstance() as Control ?? new DesignPlaceholder(component.TypeName);
    _controls[component.Name] = control;
    _names[control] = component.Name;

    // Own properties first, so a container has its written size before its children are laid out in it.
    if (type is not null && control is not DesignPlaceholder)
      foreach (var property in component.Properties)
        this.Apply(control, type, property);
    else
      foreach (var property in component.Properties)
        ApplyLayout(control, property);

    foreach (var child in component.Children)
      control.Controls.Add(this.BuildControl(child, catalog));

    return control;
  }

  /// <summary>Sets one property on a live control; values outside the convertible subset and nested paths keep the default.
  /// <c>Visible</c> is not replayed: the designer shows hidden controls.</summary>
  private void Apply(Control control, DesignerTypeInfo type, DesignProperty property) {
    if (property.Name == "Visible" || type.FindProperty(property.Name) is not { } info)
      return;

    if (!DesignValueConverter.TryConvert(property.Value, info.PropertyType, this.Find, out var value))
      return;

    try {
      info.SetValue(control, value);
    } catch (Exception e) when (e is ArgumentException or InvalidOperationException or NotSupportedException or InvalidCastException) {
      // A value the control rejects keeps its default; the document still holds it.
    }
  }

  private static bool TryConvert<T>(DesignValue value, out T result) {
    if (DesignValueConverter.TryConvert(value, typeof(T), null, out var converted) && converted is T t) {
      result = t;
      return true;
    }

    result = default!;
    return false;
  }

  /// <summary>A placeholder has no catalog entry; it takes the layout properties only, so it sits where the control would.</summary>
  private static void ApplyLayout(Control control, DesignProperty property) {
    switch (property.Name) {
      case "Location" when TryConvert<Point>(property.Value, out var location):
        control.Location = location;
        break;
      case "Size" when TryConvert<Size>(property.Value, out var size):
        control.Size = size;
        break;
      case "Dock" when TryConvert<DockStyle>(property.Value, out var dock):
        control.Dock = dock;
        break;
      case "Anchor" when TryConvert<AnchorStyles>(property.Value, out var anchor):
        control.Anchor = anchor;
        break;
    }
  }

  /// <summary>Finds a type by its written name, then by its simple name, so ported files (<c>System.Windows.Forms.Button</c>) resolve too.</summary>
  internal static DesignerTypeInfo? Resolve(DesignerCatalog catalog, string typeName) {
    if (catalog.Find(typeName) is { } type)
      return type;

    // The designer file imports the toolkit only, so a simple name another catalogued type shares is still the toolkit's.
    var dot = typeName.LastIndexOf('.');
    return dot < 0 ? catalog.Find(ToolkitNamespace + typeName) : catalog.Find(typeName[(dot + 1)..]);
  }

  private const string ToolkitNamespace = "Hawkynt.NativeForms.";
}
