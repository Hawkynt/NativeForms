namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The thin host of a <see cref="DesignInspector"/>: a <see cref="TabControl"/> with a Properties tab and
/// an Events tab, each a toolkit <see cref="PropertyGrid"/> over the inspector's rows. A double-click on
/// an event row creates or opens that event's handler and raises <see cref="HandlerActivated"/>.
/// </summary>
public sealed class DesignInspectorView : TabControl {
  /// <summary>Shows an inspector.</summary>
  public DesignInspectorView(DesignInspector inspector) {
    ArgumentNullException.ThrowIfNull(inspector);
    this.Inspector = inspector;
    this.Properties = new() { Dock = DockStyle.Fill };
    this.Events = new() { Dock = DockStyle.Fill };

    var properties = new TabPage { Text = "Properties" };
    properties.Controls.Add(this.Properties);
    var events = new TabPage { Text = "Events" };
    events.Controls.Add(this.Events);
    var spacing = new TabPage { Text = "Spacing" };
    var layout = new TabPage { Text = "Anchor & Dock" };
    this.TabPages.AddRange(properties, events, spacing, layout);
    DesignSpacing? editor = null;
    this.SelectedIndexChanged += (_, _) => {
      if (this.SelectedTab == spacing) {
        if (editor is null) {
          editor = new(inspector);
          spacing.Controls.Add(new SpacingPanel(editor) { Dock = DockStyle.Fill });
        }
        inspector.Surface.Spacing = editor;
      } else if (editor is not null) {
        editor.Cancel();
        inspector.Surface.Spacing = null;
      }
      if (this.SelectedTab == layout && this.AnchorDock is null) {
        this.AnchorDock = new(inspector);
        layout.Controls.Add(new AnchorDockPanel(this.AnchorDock) { Dock = DockStyle.Fill });
      }
    };

    this.Events.DoubleClick += (_, _) => {
      if (this.Events.SelectedRow is { } row)
        this.ActivateEvent(row.Name);
    };

    inspector.RowsChanged += (_, _) => this.ShowRows();
    this.ShowRows();
  }

  /// <summary>The inspector shown.</summary>
  public DesignInspector Inspector { get; }

  /// <summary>The grid of the Properties tab.</summary>
  public PropertyGrid Properties { get; }

  /// <summary>The grid of the Events tab.</summary>
  public new PropertyGrid Events { get; }

  /// <summary>The Anchor &amp; Dock tab's editor, made when the tab is first shown.</summary>
  internal DesignAnchorDock? AnchorDock { get; private set; }

  /// <summary>Raised with the handler's name after a double-click created or found it, so the host can show it in the code-behind.</summary>
  public event EventHandler<string>? HandlerActivated;

  /// <summary>Creates or opens the handler of an event of the selected component, as a double-click on its row does.</summary>
  /// <returns>The handler's name, or <see langword="null"/> when refused.</returns>
  public string? ActivateEvent(string? eventName) {
    string? handler;
    try {
      handler = this.Inspector.CreateDefaultHandler(eventName);
    } catch (Exception e) when (e is InvalidOperationException or ArgumentException) {
      return null;
    }

    if (handler is not null)
      this.HandlerActivated?.Invoke(this, handler);

    return handler;
  }

  /// <summary>Refills both grids, keeping the selected row by name.</summary>
  private void ShowRows() {
    Fill(this.Properties, this.Inspector.PropertyRows);
    Fill(this.Events, this.Inspector.EventRows);
  }

  private static void Fill(PropertyGrid grid, IReadOnlyList<PropertyGridRow> rows) {
    var selected = grid.SelectedRow?.Name;
    grid.ClearRows();
    foreach (var row in rows)
      grid.AddRow(row);

    if (selected is not null && rows.FirstOrDefault(r => r.Name == selected) is { } again)
      grid.SelectedRow = again;
  }
}
