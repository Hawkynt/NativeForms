using Hawkynt.NativeForms.Diagrams;

namespace Hawkynt.NativeForms.Demo;

internal sealed partial class MainForm {
  /// <summary>
  /// The Diagrams page (#556): a <see cref="DiagramControl"/> from the diagram package and the list of its types.
  /// The wheel zooms, dragging pans, a click selects and reports the element in the status line.
  /// </summary>
  private TabPage BuildDiagramsPage() {
    var page = new TabPage("Diagrams") { ImageIndex = _IconGreen };
    var types = new ListBox { Bounds = new(16, 12, 170, 530), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom };
    var diagram = new DiagramControl {
      Bounds = new(196, 12, 790, 530),
      Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
      SelectionMode = DiagramSelectionMode.Multiple,
      ShowZoomIndicator = true,
      EnableAnimation = true,
    };
    var values = Enum.GetValues<DiagramType>();
    foreach (var type in values)
      types.Items.Add(type.ToString());
    types.SelectedIndexChanged += (_, _) => {
      if (types.SelectedIndex >= 0)
        DiagramGallery.Show(diagram, values[types.SelectedIndex]);
    };
    diagram.ElementClicked += (_, e) => this.SetStatus($"Diagram: {e.Element} clicked.");
    types.SelectedIndex = (int)DiagramType.Network;

    page.Controls.AddRange(types, diagram);
    this.Publish("diagrams.types", types);
    this.Publish("diagrams.diagram", diagram);
    return page;
  }
}
