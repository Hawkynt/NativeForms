using System.Drawing;
using System.Text;

namespace Hawkynt.NativeForms.WinForms;

// What a screen reader reads of related rows (#1153): the links as children of their row, and before the column headers the
// parent rows and the caption's two buttons. Names, roles, states and actions as DataGridRelationshipRow,
// DataGridParentRows and DataGridState of dotnet/winforms v3.0.0; the buttons had no element there.
public partial class DataGrid {
  /// <inheritdoc/>
  protected override AccessibleObject CreateAccessibilityInstance() => new DataGridAccessibleObject(this);

  private protected override DataGridViewRow.DataGridViewRowAccessibleObject CreateAccessibleRow(int modelIndex) => new RowElement(this, modelIndex);

  private protected override int HeaderBandHeight => this.BandHeight;

  /// <summary>The elements the grid has beside those of its table; <see langword="null"/> before anybody asked.</summary>
  private DataGridAccessibleObject? Accessible => this.HasAccessibilityObject ? this.AccessibilityObject as DataGridAccessibleObject : null;

  /// <summary>A row, or all of them for -1, expanded or collapsed.</summary>
  private void TellExpanded(int row) {
    if (this.Accessible is not { } grid)
      return;
    if (row >= 0)
      this.NotifyAccessible(AccessibleEvent.StateChange, grid.RowFor(row));
    else
      this.NotifyAccessible(AccessibleEvent.Reorder);
  }

  /// <summary>The keyboard came to a link, or left the links for a cell.</summary>
  private void TellFocusedLink() {
    if (this.Accessible?.GetFocused() is { } focused)
      this.NotifyAccessible(AccessibleEvent.Focus, focused);
  }

  /// <summary>The parent rows show or hide.</summary>
  private void TellParentRows() {
    if (this.Accessible is not { } grid || _relations is not { Parents.Count: > 0 })
      return;
    this.NotifyAccessible(AccessibleEvent.StateChange, grid.Parents);
    this.NotifyAccessible(AccessibleEvent.StateChange, grid.Details);
  }

  /// <summary>The grid: the parent rows and the caption's buttons while it has them, then the table's headers and rows.</summary>
  private sealed class DataGridAccessibleObject(DataGrid grid) : DataGridViewAccessibleObject(grid) {
    public AccessibleObject Parents => field ??= new ParentRowsElement(grid);
    public AccessibleObject Back => field ??= new ButtonElement(grid, back: true);
    public AccessibleObject Details => field ??= new ButtonElement(grid, back: false);

    private int LeadingCount => (grid._relations is { Parents.Count: > 0 } ? 1 : 0) + (grid.HasBackButton ? 1 : 0) + (grid.HasDetailsButton ? 1 : 0);

    /// <inheritdoc/>
    public override int GetChildCount() => this.LeadingCount + base.GetChildCount();

    /// <inheritdoc/>
    public override AccessibleObject? GetChild(int index) {
      var leading = this.LeadingCount;
      if (index >= leading || index < 0)
        return base.GetChild(index - leading);
      return index == 0 ? this.Parents : index == 1 && grid.HasBackButton ? this.Back : this.Details;
    }

    /// <inheritdoc/>
    public override AccessibleObject? GetFocused()
      => grid.FocusedLink is >= 0 and var link && this.RowFor(grid.SelectedRowIndex) is RowElement row ? row.LinkFor(link) : base.GetFocused();

    /// <inheritdoc/>
    public override AccessibleObject? HitTest(int x, int y) {
      if (!this.Bounds.Contains(x, y))
        return null;

      var client = grid.PointToClient(new(x, y));
      if (client.Y < grid.BandHeight) {
        if (grid.HasBackButton && this.Back.Bounds.Contains(x, y))
          return this.Back;
        if (grid.HasDetailsButton && this.Details.Bounds.Contains(x, y))
          return this.Details;
        return client.Y >= grid.CaptionHeight && grid.ParentRowsHeight > 0 ? this.Parents.HitTest(x, y) : this;
      }

      return grid.LinkAt(client.X, client.Y) is (>= 0 and var linked, var link) && this.RowFor(linked) is RowElement row ? row.LinkFor(link) : base.HitTest(x, y);
    }
  }

  /// <summary>A row: its cells, then a link per relation, which are invisible until the row expands.</summary>
  private sealed class RowElement(DataGrid grid, int index) : DataGridViewRow.DataGridViewRowAccessibleObject(grid.Rows[index]) {
    private LinkElement[] _links = [];

    private int LinkCount => grid.HasLinks ? grid._relations.Names.Length : 0;

    public DataGrid Grid => grid;
    public int Index => index;
    public bool Expanded => index < grid.Items.Count && grid.HasLinks && grid.IsExpandedItem(grid.Items[index]);

    public LinkElement? LinkFor(int link) {
      if (link < 0 || link >= this.LinkCount)
        return null;
      for (var i = _links.Length; i <= link; ++i)
        _links = [.. _links, new(this, i)];
      return _links[link];
    }

    /// <inheritdoc/>
    public override AccessibleStates State => base.State | (this.LinkCount == 0 ? AccessibleStates.None : this.Expanded ? AccessibleStates.Expanded : AccessibleStates.Collapsed);

    /// <inheritdoc/>
    public override string? DefaultAction => this.LinkCount == 0 ? null : this.Expanded ? "Collapse" : "Expand";

    /// <inheritdoc/>
    public override void DoDefaultAction() {
      if (this.LinkCount > 0 && index < grid.Items.Count)
        grid.SetExpanded(index, !this.Expanded);
    }

    /// <inheritdoc/>
    public override int GetChildCount() => base.GetChildCount() + this.LinkCount;

    /// <inheritdoc/>
    public override AccessibleObject? GetChild(int child) => base.GetChildCount() is var cells && child < cells ? base.GetChild(child) : this.LinkFor(child - cells);

    /// <inheritdoc/>
    public override AccessibleObject? GetFocused() => grid.SelectedRowIndex == index && grid.FocusedLink is >= 0 and var link ? this.LinkFor(link) : base.GetFocused();
  }

  /// <summary>A link below a row, named as its relation.</summary>
  private sealed class LinkElement(RowElement row, int link) : AccessibleObject {
    private string? Relation => row.Grid._relations is { } relations && link < relations.Names.Length ? relations.Names[link] : null;

    /// <inheritdoc/>
    public override AccessibleObject? Parent => row;

    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.Link;

    /// <inheritdoc/>
    public override string? Name => this.Relation;

    /// <inheritdoc/>
    public override string? Value => this.Relation;

    /// <inheritdoc/>
    public override AccessibleStates State {
      get {
        if (this.Relation is null || row.Index >= row.Grid.Items.Count)
          return AccessibleStates.Unavailable;

        var state = AccessibleStates.Selectable | AccessibleStates.Focusable | AccessibleStates.Linked;
        if (!row.Expanded)
          state |= AccessibleStates.Invisible;
        else if (this.Bounds.IsEmpty)
          state |= AccessibleStates.Offscreen;
        if (row.Grid.Focused && row.Grid.SelectedRowIndex == row.Index && row.Grid.FocusedLink == link)
          state |= AccessibleStates.Focused;
        return state;
      }
    }

    /// <inheritdoc/>
    public override Rectangle Bounds {
      get {
        var (grid, index) = (row.Grid, row.Index);
        if (!row.Expanded || grid.GetRowDisplayRectangle(index, false) is not { Height: > 0 } shown)
          return Rectangle.Empty;
        var strip = grid.RowStripHeight(grid.Items[index]);
        return grid.AccessibleScreenBounds(grid.LinkBounds(grid.LinkBox(new(0, shown.Bottom - strip, grid.Width, strip)), link));
      }
    }

    /// <inheritdoc/>
    public override string? DefaultAction => "Navigate";

    /// <inheritdoc/>
    public override void DoDefaultAction() {
      if (this.Relation is { } relation && row.Index < row.Grid.Items.Count)
        row.Grid.NavigateTo(row.Index, relation);
    }

    /// <inheritdoc/>
    public override void Focus() {
      var (grid, index) = (row.Grid, row.Index);
      if (this.Relation is null || index >= grid.Items.Count)
        return;
      if (!row.Expanded)
        grid.SetExpanded(index, true);
      grid.Focus();
      grid.SelectedRowIndex = index;
      if (grid.SelectedRowIndex == index && grid.EndSession(abort: false))
        grid.FocusLink(index, link);
    }
  }

  /// <summary>The list of the rows navigated from.</summary>
  private sealed class ParentRowsElement(DataGrid grid) : AccessibleObject {
    private List<ParentRow> Rows => grid._relations?.Parents ?? [];

    /// <inheritdoc/>
    public override AccessibleObject? Parent => grid.AccessibilityObject;

    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.List;

    /// <inheritdoc/>
    public override string? Name => "Parent Rows";

    /// <inheritdoc/>
    public override AccessibleStates State => AccessibleStates.ReadOnly | (this.Rows.Count == 0 ? AccessibleStates.Invisible : AccessibleStates.None)
      | (grid.ParentRowsVisible ? AccessibleStates.Expanded : AccessibleStates.Collapsed);

    /// <inheritdoc/>
    public override Rectangle Bounds => grid.AccessibleScreenBounds(new(0, grid.CaptionHeight, grid.Width, grid.ParentRowsHeight));

    /// <inheritdoc/>
    public override string? DefaultAction => grid.AllowNavigation ? "Navigate Back" : null;

    /// <inheritdoc/>
    public override void DoDefaultAction() {
      if (grid.AllowNavigation)
        grid.NavigateBack();
    }

    /// <inheritdoc/>
    public override int GetChildCount() => this.Rows.Count;

    /// <inheritdoc/>
    public override AccessibleObject? GetChild(int index) => index >= 0 && index < this.Rows.Count ? this.Rows[index].Accessible ??= new ParentRowElement(grid, this, this.Rows[index]) : null;
  }

  /// <summary>A row navigated from: its table and its fields.</summary>
  private sealed class ParentRowElement(DataGrid grid, AccessibleObject list, ParentRow row) : AccessibleObject {
    /// <inheritdoc/>
    public override AccessibleObject? Parent => list;

    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.ListItem;

    /// <inheritdoc/>
    public override string? Name => "Parent Row";

    /// <inheritdoc/>
    /// <remarks>All fields, whatever <see cref="ParentRowsLabelStyle"/> leaves out and the arrows scrolled away.</remarks>
    public override string? Value {
      get {
        var text = new StringBuilder(ListBindingHelper.GetListName(row.Manager.List, null)).Append(": ");
        for (var i = 0; i < row.Columns.Length; ++i)
          text.Append(i == 0 ? "" : ", ").Append(row.Columns[i].HeaderText).Append(": ").Append(row.Columns[i].TextOf(ItemOf(row)));
        return text.ToString();
      }
    }

    /// <inheritdoc/>
    public override AccessibleStates State => AccessibleStates.ReadOnly | (this.Bounds.IsEmpty ? AccessibleStates.Invisible : AccessibleStates.None);

    /// <inheritdoc/>
    public override Rectangle Bounds
      => grid.ParentRowsHeight > 0 && grid._relations!.Parents.IndexOf(row) is >= 0 and var index
        ? grid.AccessibleScreenBounds(new(0, grid.CaptionHeight + index * grid.ParentRowHeight, grid.Width, grid.ParentRowHeight)) : Rectangle.Empty;
  }

  /// <summary>One of the caption's buttons: back to the parent row, or the parent rows shown and hidden.</summary>
  private sealed class ButtonElement(DataGrid grid, bool back) : AccessibleObject {
    private bool Exists => back ? grid.HasBackButton : grid.HasDetailsButton;

    /// <inheritdoc/>
    public override AccessibleObject? Parent => grid.AccessibilityObject;

    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.PushButton;

    /// <inheritdoc/>
    public override string? Name => back ? "Back" : "Show Parent Rows";

    /// <inheritdoc/>
    public override string? Description => back ? "Navigates back to the parent rows." : "Shows/Hides the parent rows for the current set of child rows.";

    /// <inheritdoc/>
    public override string? KeyboardShortcut => back ? "Alt+Left" : grid.ParentRowsVisible ? "Ctrl+PgUp" : "Ctrl+PgDn";

    /// <inheritdoc/>
    public override AccessibleStates State => !this.Exists ? AccessibleStates.Invisible
      : back ? AccessibleStates.None : grid.ParentRowsVisible ? AccessibleStates.Expanded : AccessibleStates.Collapsed;

    /// <inheritdoc/>
    public override Rectangle Bounds => this.Exists ? grid.AccessibleScreenBounds(grid.CaptionButton(back)) : Rectangle.Empty;

    /// <inheritdoc/>
    public override string? DefaultAction => "Press";

    /// <inheritdoc/>
    public override void DoDefaultAction() {
      if (!this.Exists)
        return;
      if (back)
        grid.OnBackButtonClicked(grid, EventArgs.Empty);
      else
        grid.OnShowParentDetailsButtonClicked(grid, EventArgs.Empty);
    }
  }
}
