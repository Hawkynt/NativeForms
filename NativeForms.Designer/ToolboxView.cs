using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The toolbox: the catalog's toolbox types with their icons, grouped by category. Drag an item onto the
/// design surface to place it there, or double-click it (or press Enter) to add it to the selected container.
/// </summary>
internal sealed class ToolboxView : TreeView {
  private const int DragThreshold = 4;
  private Point? _press;

  /// <summary>Lists a catalog's toolbox, each type with its icon (<see cref="DesignerIcons.ToolboxKey"/>).</summary>
  public ToolboxView(DesignerCatalog catalog) {
    ArgumentNullException.ThrowIfNull(catalog);
    this.HideSelection = false;
    var groups = Groups(catalog);
    this.ImageList = DesignerIcons.CreateImageList(16, [.. groups.SelectMany(g => g.Types).Select(DesignerIcons.ToolboxKey)]);
    foreach (var group in groups) {
      var category = new TreeNode(group.Category);
      foreach (var type in group.Types) {
        var icon = DesignerIcons.ToolboxKey(type);
        category.Nodes.Add(new TreeNode(type.Name) {
          Tag = ReferenceEquals(catalog.Find(type.Name), type) ? type.Name : type.FullName,
          ImageKey = icon,
          SelectedImageKey = icon,
        });
      }

      this.Nodes.Add(category);
      category.Expand();
    }

    this.DoubleClick += (_, _) => this.ActivateSelected();
    this.KeyDown += (_, e) => {
      if (e.KeyCode == Keys.Enter)
        this.ActivateSelected();
    };
  }

  /// <summary>Raised with the type name when an item is double-clicked or Enter is pressed on it.</summary>
  public event EventHandler<string>? ItemActivated;

  /// <summary>The type name of the selected item, or <see langword="null"/> for a category or nothing.</summary>
  public string? SelectedType => this.SelectedNode?.Tag as string;

  /// <summary>
  /// The toolkit's toolbox groups in the order a form is usually built from them: what nearly every form
  /// needs first, the specialised controls after, the non-visual components last. Names a type gives
  /// with <c>[DesignerCategory]</c>; a group of another library follows them, in name order.
  /// </summary>
  public static readonly string[] CategoryOrder = [
    ProjectCatalog.UserControlCategory,
    "Common controls", "Text input", "Selectors", "Date and time", "Data and visualization",
    "Containers and layout", "Menus and navigation", "Components",
  ];

  /// <summary>The toolbox types by category, the categories in <see cref="CategoryOrder"/>, then the rest and the types each in name order.</summary>
  public static IReadOnlyList<(string Category, IReadOnlyList<DesignerTypeInfo> Types)> Groups(DesignerCatalog catalog) {
    ArgumentNullException.ThrowIfNull(catalog);
    return [.. catalog.Toolbox
      .GroupBy(t => t.Category, StringComparer.Ordinal)
      .OrderBy(g => Rank(g.Key))
      .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
      .Select(g => (g.Key, (IReadOnlyList<DesignerTypeInfo>)[.. g.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)]))];

    static int Rank(string category) {
      var index = Array.IndexOf(CategoryOrder, category);
      return index < 0 ? CategoryOrder.Length : index;
    }
  }

  /// <summary>Raises <see cref="ItemActivated"/> for the selected item.</summary>
  /// <returns>Whether an item was selected.</returns>
  public bool ActivateSelected() {
    if (this.SelectedType is not { } type)
      return false;

    this.ItemActivated?.Invoke(this, type);
    return true;
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    _press = e.Button == MouseButtons.Left && this.SelectedType is not null ? new Point(e.X, e.Y) : null;
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    if (_press is not { } press || Math.Abs(e.X - press.X) < DragThreshold && Math.Abs(e.Y - press.Y) < DragThreshold)
      return;

    _press = null;
    if (this.SelectedType is { } type)
      this.DoDragDrop(type, DragDropEffects.Copy);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    _press = null;
    base.OnMouseUp(e);
  }
}
