using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using Hawkynt.NativeForms.Diagrams;
using Hawkynt.NativeForms.Diagrams.WinForms;
using Hawkynt.NativeForms.Diagrams.WinForms.Renderers;

namespace Hawkynt.NativeForms.Tests.Diagrams;

/// <summary>The members of FrameworkExtensions' diagram data the toolkit's does not carry (#557).</summary>
[TestFixture]
internal sealed class FrameworkDiagramDataTests {
  [Test]
  public void BuildTree_puts_nodes_under_their_parents_and_says_how_deep_they_are() {
    var nodes = new DiagramControl().HierarchyNodes;
    foreach (var (id, parent) in new[] { ("root", null), ("a", "root"), ("b", "root"), ("a1", "a"), ("lost", "nobody") })
      nodes.Add(new() { Id = id, ParentId = parent });

    var root = nodes.BuildTree()!;
    nodes.BuildTree();

    Assert.Multiple(() => {
      Assert.That(root.Id, Is.EqualTo("root"));
      Assert.That(root.Children.Select(static n => n.Id), Is.EqualTo(new[] { "a", "b" }), "a second call adds nothing");
      Assert.That(nodes.Select(static n => n.Depth), Is.EqualTo(new[] { 0, 1, 1, 2, 0 }));
      Assert.That(new DiagramControl().HierarchyNodes.BuildTree(), Is.Null);
    });
  }

  [Test]
  public void A_list_assigned_to_an_element_becomes_its_content() {
    var node = new DiagramClassNode { Id = "c" };
    var live = node.Fields;
    node.FieldList = [new() { Name = "x" }, new() { Name = "y" }];
    node.FieldList = [.. node.FieldList.Skip(1)];
    var set = new DiagramSetIntersection { SetIdList = ["a", "b"] };
    Assert.Multiple(() => {
      Assert.That(live.Select(static m => m.Name), Is.EqualTo(new[] { "y" }), "the list the element owns stays the same one");
      Assert.That(set.SetIds, Is.EqualTo(new[] { "a", "b" }));
      node.FieldList = null!;
      Assert.That(live, Is.Empty);
    });
  }

  [Test]
  public void The_renderer_of_a_type_is_there_to_be_asked_for() {
    var mine = new TreeDiagramRenderer();
    DiagramRenderers.Register(DiagramType.Arc, mine);
    try {
      Assert.That(GraphicsDiagramRenderer.Registered(DiagramType.Arc), Is.SameAs(mine));
      Assert.That(GraphicsDiagramRenderer.Registered(DiagramType.Tree).DiagramType, Is.EqualTo(DiagramType.Tree));
    } finally {
      DiagramRenderers.Register(DiagramType.Arc, null);
    }
  }

  [Test]
  public void A_tree_renderer_grows_the_way_it_is_told() {
    static PointF Grown(TreeOrientation orientation) {
      var diagram = new DiagramControl { DiagramType = DiagramType.Tree, Bounds = new(0, 0, 500, 300), CustomRenderer = new TreeDiagramRenderer { Orientation = orientation } };
      diagram.HierarchyNodes.Add(new() { Id = "r", Label = "r" });
      diagram.HierarchyNodes.Add(new() { Id = "c", Label = "c", ParentId = "r" });
      var painted = DiagramSamples.Realize(diagram, out _).RaisePaint().Operations;
      var (root, child) = (At(painted, "r"), At(painted, "c"));
      return new(child.X - root.X, child.Y - root.Y);
    }

    static PointF At(IEnumerable<string> operations, string label) {
      var parts = operations.First(o => o.StartsWith("text ", StringComparison.Ordinal) && o.Contains($"\"{label}\"", StringComparison.Ordinal));
      var numbers = System.Text.RegularExpressions.Regex.Match(parts, @"(-?\d+),(-?\d+)");
      return new(int.Parse(numbers.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), int.Parse(numbers.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));
    }

    Assert.Multiple(() => {
      Assert.That(Grown(TreeOrientation.TopDown).Y, Is.GreaterThan(0));
      Assert.That(Grown(TreeOrientation.LeftRight).X, Is.GreaterThan(0));
      Assert.That(Grown(TreeOrientation.RightLeft).X, Is.LessThan(0));
    });
  }
}
