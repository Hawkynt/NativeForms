using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="GraphView"/>: the node/port/edge model, connecting by drag under <see cref="GraphView.CanConnect"/>,
/// selection (click, Ctrl/Shift, band), deleting, zoom and pan, the minimap, path highlighting, groups,
/// keyboard navigation along edges, the pluggable layout and the virtualized, allocation-free paint.
/// </summary>
[TestFixture]
internal sealed class GraphViewTests {
  private static GraphView Create(out HeadlessCanvasPeer canvas, int width = 800, int height = 600) {
    var view = new GraphView { Bounds = new(0, 0, width, height) };
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, width + 40, height + 40) };
    form.Controls.Add(view);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return view;
  }

  /// <summary>Two nodes side by side: "a" with an output, "b" with an input, 200 units apart.</summary>
  private static (GraphNode A, GraphPort Out, GraphNode B, GraphPort In) TwoNodes(GraphView view, string? outTag = null, string? inTag = null) {
    var a = view.Nodes.Add("a", "Source", new PointF(20, 20));
    var output = a.Ports.AddOutput("value", outTag);
    var b = view.Nodes.Add("b", "Sink", new PointF(400, 20));
    var input = b.Ports.AddInput("value", inTag);
    return (a, output, b, input);
  }

  private static Point At(GraphView view, PointF graph) {
    var p = view.GraphToClient(graph);
    return new Point((int)Math.Round(p.X), (int)Math.Round(p.Y));
  }

  private static void Drag(HeadlessCanvasPeer canvas, Point from, Point to, MouseButtons button = MouseButtons.Left, KeyModifiers modifiers = KeyModifiers.None) {
    canvas.RaiseMouseDown(from.X, from.Y, button, modifiers);
    canvas.RaiseMouseMove((from.X + to.X) / 2, (from.Y + to.Y) / 2);
    canvas.RaiseMouseMove(to.X, to.Y);
    canvas.RaiseMouseUp(to.X, to.Y, button, modifiers);
  }

  private static void Click(HeadlessCanvasPeer canvas, Point at, KeyModifiers modifiers = KeyModifiers.None) {
    canvas.RaiseMouseDown(at.X, at.Y, MouseButtons.Left, modifiers);
    canvas.RaiseMouseUp(at.X, at.Y, MouseButtons.Left, modifiers);
  }

  // ---- model ----

  [Test]
  public void Ports_are_laid_out_in_rows_inputs_left_and_outputs_right() {
    var view = Create(out _);
    var node = view.Nodes.Add("n", "Node", new PointF(100, 50));
    var in0 = node.Ports.AddInput("x");
    var in1 = node.Ports.AddInput("y");
    var out0 = node.Ports.AddOutput("sum");

    var size = node.Bounds.Size;
    Assert.Multiple(() => {
      Assert.That(node.GetPortLocation(in0), Is.EqualTo(new PointF(100, 50 + 24 + 10)));
      Assert.That(node.GetPortLocation(in1), Is.EqualTo(new PointF(100, 50 + 24 + 30)));
      Assert.That(node.GetPortLocation(out0), Is.EqualTo(new PointF(100 + size.Width, 50 + 24 + 10)));
      Assert.That(size, Is.EqualTo(new SizeF(160, 24 + (2 * 20) + 6)), "two rows: the taller column decides");
      Assert.That(node.Ports.InputCount, Is.EqualTo(2));
      Assert.That(node.Ports.OutputCount, Is.EqualTo(1));
    });
  }

  [Test]
  public void An_explicit_size_wins_over_the_automatic_one_and_body_lines_grow_the_card() {
    var view = Create(out _);
    var sized = view.Nodes.Add(new GraphNode("s") { Size = new SizeF(90, 70) });
    var body = view.Nodes.Add(new GraphNode("b") { BodyText = "one\ntwo\nthree" });

    Assert.Multiple(() => {
      Assert.That(sized.Bounds.Size, Is.EqualTo(new SizeF(90, 70)));
      Assert.That(body.Bounds.Height, Is.EqualTo(24 + (3 * 18) + 6));
    });
  }

  [Test]
  public void Removing_a_node_removes_its_edges_and_frees_its_ports() {
    var view = Create(out _);
    var (a, output, b, input) = TwoNodes(view);
    view.Edges.Add(output, input);

    view.Nodes.Remove(b);

    Assert.Multiple(() => {
      Assert.That(view.Edges, Is.Empty);
      Assert.That(view.Edges.CountAttachedTo(output), Is.Zero);
      Assert.That(b.View, Is.Null);
      Assert.That(view.Nodes.Find("b"), Is.Null);
      Assert.That(view.Nodes.Find("a"), Is.SameAs(a));
    });
  }

  [Test]
  public void An_edge_to_a_node_of_another_view_is_refused() {
    var view = Create(out _);
    var other = new GraphView();
    var a = view.Nodes.Add("a", "A");
    var stranger = other.Nodes.Add("x", "X");

    Assert.That(() => view.Edges.Add(a, stranger), Throws.ArgumentException);
  }

  [Test]
  public void A_node_cannot_join_two_views_and_a_group_cannot_contain_itself() {
    var view = Create(out _);
    var node = view.Nodes.Add("a", "A");
    var outer = view.Groups.Add("o", "Outer");
    var inner = view.Groups.Add("i", "Inner", outer);

    Assert.Multiple(() => {
      Assert.That(() => new GraphView().Nodes.Add(node), Throws.ArgumentException);
      Assert.That(() => outer.Parent = inner, Throws.ArgumentException);
      Assert.That(inner.IsWithin(outer), Is.True);
      Assert.That(outer.IsWithin(inner), Is.False);
    });
  }

  // ---- connecting ----

  [Test]
  public void Dragging_an_output_onto_an_accepted_input_raises_creating_and_created_and_adds_the_edge() {
    var view = Create(out var canvas);
    var (a, output, b, input) = TwoNodes(view);
    var seen = new List<string>();
    view.CanConnect = (o, i) => {
      seen.Add($"can {o.Name}->{i.Name}");
      return true;
    };
    GraphEdgeCreatingEventArgs? creating = null;
    GraphEdge? created = null;
    view.EdgeCreating += (_, e) => creating = e;
    view.EdgeCreated += (_, e) => created = e.Edge;

    Drag(canvas, At(view, a.GetPortLocation(output)), At(view, b.GetPortLocation(input)));

    Assert.Multiple(() => {
      Assert.That(creating, Is.Not.Null);
      Assert.That(creating!.Source, Is.SameAs(output));
      Assert.That(creating.Target, Is.SameAs(input));
      Assert.That(created, Is.Not.Null);
      Assert.That(view.Edges, Is.EquivalentTo(new[] { created }));
      Assert.That(created!.SourcePort, Is.SameAs(output));
      Assert.That(created.TargetPort, Is.SameAs(input));
      Assert.That(seen, Does.Contain("can value->value"));
    });
  }

  [Test]
  public void A_drag_refused_by_CanConnect_creates_nothing() {
    var view = Create(out var canvas);
    var (a, output, b, input) = TwoNodes(view);
    view.CanConnect = (_, _) => false;
    var events = 0;
    view.EdgeCreating += (_, _) => ++events;
    view.EdgeCreated += (_, _) => ++events;

    Drag(canvas, At(view, a.GetPortLocation(output)), At(view, b.GetPortLocation(input)));

    Assert.Multiple(() => {
      Assert.That(view.Edges, Is.Empty);
      Assert.That(events, Is.Zero);
    });
  }

  [Test]
  public void Cancelling_EdgeCreating_keeps_the_edge_out() {
    var view = Create(out var canvas);
    var (a, output, b, input) = TwoNodes(view);
    var created = 0;
    view.EdgeCreating += (_, e) => e.Cancel = true;
    view.EdgeCreated += (_, _) => ++created;

    Drag(canvas, At(view, a.GetPortLocation(output)), At(view, b.GetPortLocation(input)));

    Assert.Multiple(() => {
      Assert.That(view.Edges, Is.Empty);
      Assert.That(created, Is.Zero);
    });
  }

  [Test]
  public void Dragging_from_an_input_to_an_output_creates_the_edge_output_first() {
    var view = Create(out var canvas);
    var (a, output, b, input) = TwoNodes(view);

    Drag(canvas, At(view, b.GetPortLocation(input)), At(view, a.GetPortLocation(output)));

    Assert.That(view.Edges, Has.Count.EqualTo(1));
    Assert.Multiple(() => {
      Assert.That(view.Edges[0].SourcePort, Is.SameAs(output));
      Assert.That(view.Edges[0].TargetPort, Is.SameAs(input));
    });
  }

  [Test]
  public void A_drop_on_empty_space_or_while_read_only_creates_nothing() {
    var view = Create(out var canvas);
    var (a, output, b, input) = TwoNodes(view);

    Drag(canvas, At(view, a.GetPortLocation(output)), new Point(300, 500));
    view.ReadOnly = true;
    Drag(canvas, At(view, a.GetPortLocation(output)), At(view, b.GetPortLocation(input)));

    Assert.That(view.Edges, Is.Empty);
  }

  [Test]
  public void The_default_rule_checks_type_tags_duplicates_and_single_multiplicity() {
    var view = Create(out _);
    var (_, output, b, input) = TwoNodes(view, "int", "int");
    var stringIn = b.Ports.AddInput("text", "string");
    var anyIn = b.Ports.AddInput("any");
    var single = b.Ports.Add(new GraphPort("once", GraphPortDirection.Input) { Multiplicity = GraphPortMultiplicity.Single });

    Assert.Multiple(() => {
      Assert.That(view.CanConnectPorts(output, input), Is.True, "equal tags");
      Assert.That(view.CanConnectPorts(output, stringIn), Is.False, "different tags");
      Assert.That(view.CanConnectPorts(output, anyIn), Is.True, "an untagged port takes anything");
      Assert.That(view.CanConnectPorts(output, output), Is.False, "same direction");
      Assert.That(view.CanConnectPorts(input, output), Is.True, "either order");
    });

    Assert.That(view.ConnectPorts(output, input), Is.Not.Null);
    Assert.That(view.ConnectPorts(output, single), Is.Not.Null);
    var other = view.Nodes.Add("c", "Other", new PointF(20, 200)).Ports.AddOutput("v");
    Assert.Multiple(() => {
      Assert.That(view.CanConnectPorts(output, input), Is.False, "already joined");
      Assert.That(view.CanConnectPorts(other, single), Is.False, "a single input is taken");
    });
  }

  [Test]
  public void Two_ports_of_the_same_node_never_connect() {
    var view = Create(out _);
    var node = view.Nodes.Add("loop", "Loop");
    var input = node.Ports.AddInput("in");
    var output = node.Ports.AddOutput("out");
    view.CanConnect = (_, _) => true;

    Assert.That(view.CanConnectPorts(output, input), Is.False);
  }

  // ---- selection, deletion ----

  [Test]
  public void Click_selects_ctrl_click_toggles_and_a_click_on_empty_space_clears() {
    var view = Create(out var canvas);
    var (a, _, b, _) = TwoNodes(view);
    var changes = 0;
    view.SelectionChanged += (_, _) => ++changes;
    var inA = At(view, new PointF(a.Position.X + 60, a.Position.Y + 10));
    var inB = At(view, new PointF(b.Position.X + 60, b.Position.Y + 10));

    Click(canvas, inA);
    Assert.That(view.SelectedNodes, Is.EqualTo(new[] { a }));

    Click(canvas, inB, KeyModifiers.Control);
    Assert.That(view.SelectedNodes, Is.EqualTo(new[] { a, b }));

    Click(canvas, inA, KeyModifiers.Control);
    Assert.That(view.SelectedNodes, Is.EqualTo(new[] { b }));

    Click(canvas, new Point(300, 500));
    Assert.Multiple(() => {
      Assert.That(view.SelectedNodes, Is.Empty);
      Assert.That(changes, Is.EqualTo(4));
      Assert.That(view.FocusedNode, Is.SameAs(a));
    });
  }

  [Test]
  public void A_band_drag_with_shift_selects_the_nodes_it_touches() {
    var view = Create(out var canvas);
    for (var i = 0; i < 4; ++i)
      view.Nodes.Add($"n{i}", $"N{i}", new PointF(20 + (i * 180), 300));

    Drag(canvas, new Point(10, 280), new Point(400, 340), modifiers: KeyModifiers.Shift);

    Assert.That(view.SelectedNodes.Select(n => n.Id), Is.EqualTo(new[] { "n0", "n1", "n2" }));
  }

  [Test]
  public void In_select_mode_a_plain_drag_on_empty_space_draws_the_band() {
    var view = Create(out var canvas);
    view.EmptySpaceDrag = GraphEmptySpaceDrag.Select;
    view.Nodes.Add("n0", "N0", new PointF(20, 300));
    var offset = view.PanOffset;

    Drag(canvas, new Point(5, 290), new Point(200, 330));

    Assert.Multiple(() => {
      Assert.That(view.SelectedNodes, Has.Count.EqualTo(1));
      Assert.That(view.PanOffset, Is.EqualTo(offset), "no pan");
    });
  }

  [Test]
  public void Clicking_an_edge_selects_it_and_Delete_removes_the_selection() {
    var view = Create(out var canvas);
    var (a, output, b, input) = TwoNodes(view);
    var edge = view.Edges.Add(output, input);
    view.EdgeRouting = GraphEdgeRouting.Straight;
    var start = a.GetPortLocation(output);
    var end = b.GetPortLocation(input);

    Click(canvas, At(view, new PointF((start.X + end.X) / 2, start.Y)));
    Assert.That(edge.Selected, Is.True);

    canvas.RaiseKeyDown(Keys.Delete);

    Assert.Multiple(() => {
      Assert.That(view.Edges, Is.Empty);
      Assert.That(view.Nodes, Has.Count.EqualTo(2), "only the edge was selected");
    });
  }

  [Test]
  public void Deleting_a_node_takes_its_edges_and_can_be_cancelled_or_forbidden() {
    var view = Create(out var canvas);
    var (a, output, _, input) = TwoNodes(view);
    view.Edges.Add(output, input);
    a.Selected = true;

    view.SelectionDeleting += Cancel;
    canvas.RaiseKeyDown(Keys.Delete);
    Assert.That(view.Nodes, Has.Count.EqualTo(2), "cancelled");

    view.SelectionDeleting -= Cancel;
    view.ReadOnly = true;
    canvas.RaiseKeyDown(Keys.Delete);
    Assert.That(view.Nodes, Has.Count.EqualTo(2), "read-only");

    view.ReadOnly = false;
    canvas.RaiseKeyDown(Keys.Delete);
    Assert.Multiple(() => {
      Assert.That(view.Nodes.Select(n => n.Id), Is.EqualTo(new[] { "b" }));
      Assert.That(view.Edges, Is.Empty);
    });

    static void Cancel(object? sender, GraphSelectionDeletingEventArgs e) => e.Cancel = true;
  }

  // ---- moving ----

  [Test]
  public void Dragging_a_selected_node_moves_every_selected_node_and_clears_their_routes() {
    var view = Create(out var canvas);
    var (a, output, b, input) = TwoNodes(view);
    var edge = view.Edges.Add(output, input);
    edge.Route = [new PointF(250, 150)];
    a.Selected = true;
    b.Selected = true;
    GraphNodesMovedEventArgs? moved = null;
    view.NodesMoved += (_, e) => moved = e;

    Drag(canvas, At(view, new PointF(a.Position.X + 60, a.Position.Y + 10)), At(view, new PointF(a.Position.X + 90, a.Position.Y + 50)));

    Assert.Multiple(() => {
      Assert.That(a.Position, Is.EqualTo(new PointF(50, 60)));
      Assert.That(b.Position, Is.EqualTo(new PointF(430, 60)));
      Assert.That(moved, Is.Not.Null);
      Assert.That(moved!.Offset, Is.EqualTo(new SizeF(30, 40)));
      Assert.That(moved.Nodes, Has.Count.EqualTo(2));
      Assert.That(edge.Route, Is.Null);
    });
  }

  [Test]
  public void A_click_on_one_of_several_selected_nodes_narrows_the_selection_on_release() {
    var view = Create(out var canvas);
    var (a, _, b, _) = TwoNodes(view);
    a.Selected = true;
    b.Selected = true;

    Click(canvas, At(view, new PointF(b.Position.X + 60, b.Position.Y + 10)));

    Assert.That(view.SelectedNodes, Is.EqualTo(new[] { b }));
  }

  [Test]
  public void With_AllowNodeDrag_off_a_drag_leaves_the_node_in_place() {
    var view = Create(out var canvas);
    var (a, _, _, _) = TwoNodes(view);
    view.AllowNodeDrag = false;

    Drag(canvas, At(view, new PointF(a.Position.X + 60, a.Position.Y + 10)), new Point(300, 300));

    Assert.That(a.Position, Is.EqualTo(new PointF(20, 20)));
  }

  // ---- view ----

  [Test]
  public void The_wheel_zooms_about_the_pointer() {
    var view = Create(out var canvas);
    var anchor = new Point(300, 200);
    var before = view.ClientToGraph(anchor);

    canvas.RaiseMouseWheel(120, anchor.X, anchor.Y);

    var after = view.ClientToGraph(anchor);
    Assert.Multiple(() => {
      Assert.That(view.Zoom, Is.GreaterThan(1));
      Assert.That(after.X, Is.EqualTo(before.X).Within(0.01));
      Assert.That(after.Y, Is.EqualTo(before.Y).Within(0.01));
    });
  }

  [Test]
  public void Dragging_empty_space_or_with_the_middle_button_pans() {
    var view = Create(out var canvas);
    view.Nodes.Add("a", "A", new PointF(20, 20));

    Drag(canvas, new Point(400, 400), new Point(450, 430));
    Assert.That(view.PanOffset, Is.EqualTo(new PointF(50, 30)));

    Drag(canvas, At(view, new PointF(60, 30)), At(view, new PointF(60, 30)) + new Size(10, 10), MouseButtons.Middle);
    Assert.That(view.PanOffset, Is.EqualTo(new PointF(60, 40)), "the middle button pans even over a node");
  }

  [Test]
  public void The_zoom_is_clamped_and_FitToContent_frames_the_graph() {
    var view = Create(out var canvas);
    view.Nodes.Add("a", "A", new PointF(-1000, -500));
    view.Nodes.Add("b", "B", new PointF(3000, 2000));

    view.Zoom = 100;
    Assert.That(view.Zoom, Is.EqualTo(view.MaxZoom));

    canvas.RaiseKeyDown(Keys.D0, KeyModifiers.Control);

    var content = view.ContentBounds;
    var topLeft = view.GraphToClient(content.Location);
    var bottomRight = view.GraphToClient(new PointF(content.Right, content.Bottom));
    Assert.Multiple(() => {
      Assert.That(view.Zoom, Is.LessThan(1));
      Assert.That(topLeft.X, Is.GreaterThanOrEqualTo(0));
      Assert.That(topLeft.Y, Is.GreaterThanOrEqualTo(0));
      Assert.That(bottomRight.X, Is.LessThanOrEqualTo(view.Width));
      Assert.That(bottomRight.Y, Is.LessThanOrEqualTo(view.Height));
    });
  }

  [Test]
  public void A_minimap_click_centres_the_viewport_on_that_point() {
    var view = Create(out var canvas);
    view.ShowMinimap = true;
    for (var i = 0; i < 10; ++i)
      view.Nodes.Add($"n{i}", $"N{i}", new PointF(i * 400, i * 300));

    var mini = view.HitTest(new Point(view.Width - 20, view.Height - 20));
    Assert.That(mini.Area, Is.EqualTo(GraphHitArea.Minimap));

    // The minimap maps the union of the content and the visible region into its inner rectangle.
    var rect = new Rectangle(view.Width - 180 - 8, view.Height - 120 - 8, 180, 120);
    var world = RectangleF.Union(view.ContentBounds, view.VisibleGraphBounds);
    var inner = Rectangle.Inflate(rect, -4, -4);
    var scale = Math.Min(inner.Width / world.Width, inner.Height / world.Height);
    var click = new Point(rect.X + 120, rect.Y + 70);
    var originX = inner.X + ((inner.Width - (world.Width * scale)) / 2) - (world.X * scale);
    var originY = inner.Y + ((inner.Height - (world.Height * scale)) / 2) - (world.Y * scale);
    var expected = new PointF((float)((click.X - originX) / scale), (float)((click.Y - originY) / scale));

    Click(canvas, click);

    var centre = view.ClientToGraph(new PointF(view.Width / 2f, view.Height / 2f));
    Assert.Multiple(() => {
      Assert.That(centre.X, Is.EqualTo(expected.X).Within(0.5));
      Assert.That(centre.Y, Is.EqualTo(expected.Y).Within(0.5));
      Assert.That(view.SelectedNodes, Is.Empty, "a minimap click does not select");
    });
  }

  [Test]
  public void EnsureVisible_pans_a_node_into_view() {
    var view = Create(out _);
    var far = view.Nodes.Add("far", "Far", new PointF(2000, 1500));

    view.EnsureVisible(far);

    var rect = far.Bounds;
    var topLeft = view.GraphToClient(rect.Location);
    var bottomRight = view.GraphToClient(new PointF(rect.Right, rect.Bottom));
    Assert.Multiple(() => {
      Assert.That(topLeft.X, Is.GreaterThanOrEqualTo(-0.5f));
      Assert.That(bottomRight.X, Is.LessThanOrEqualTo(view.Width + 0.5f));
      Assert.That(bottomRight.Y, Is.LessThanOrEqualTo(view.Height + 0.5f));
    });
  }

  [Test]
  public void Geometry_scales_with_the_display_dpi() {
    var view = new GraphView { Bounds = new(0, 0, 400, 300) };
    var backend = new HeadlessBackend { DpiScale = 1.5 };
    var form = new Form();
    form.Controls.Add(view);
    Application.Run(form, backend);

    Assert.That(view.GraphToClient(new PointF(100, 40)), Is.EqualTo(new PointF(150, 60)));
  }

  // ---- painting ----

  [Test]
  public void Painting_touches_only_the_nodes_in_the_visible_region() {
    var view = Create(out var canvas);
    for (var row = 0; row < 50; ++row)
      for (var column = 0; column < 100; ++column)
        view.Nodes.Add($"n{row}_{column}", $"N{row}_{column}", new PointF(column * 200, row * 100));

    var visible = view.VisibleGraphBounds;
    var expected = view.Nodes.Count(n => n.Bounds.IntersectsWith(visible));
    var graphics = canvas.RaisePaint();

    var titles = graphics.TextDraws.Count(t => t.Text.StartsWith('N'));
    Assert.Multiple(() => {
      Assert.That(view.Nodes, Has.Count.EqualTo(5000));
      Assert.That(titles, Is.EqualTo(expected));
      Assert.That(expected, Is.LessThan(60), "800×600 shows a few dozen of the 5 000 cards");
      Assert.That(graphics.Operations, Has.Count.LessThan(1000));
    });
  }

  [Test]
  public void A_pan_frame_allocates_nothing() {
    var view = Create(out var canvas);
    for (var i = 0; i < 400; ++i) {
      var node = view.Nodes.Add($"n{i}", $"Node {i}", new PointF((i % 20) * 200, (i / 20) * 120));
      node.Ports.AddInput("in");
      node.Ports.AddOutput("out");
      node.BodyText = "body";
    }

    for (var i = 1; i < 400; ++i)
      view.Edges.Add(view.Nodes[i - 1].Ports[1], view.Nodes[i].Ports[0]).Label = "e";

    view.ShowMinimap = true;
    var graphics = new NullGraphics();
    canvas.RaiseMouseDown(5, 5, MouseButtons.Middle);
    for (var warm = 0; warm < 3; ++warm) {
      canvas.RaiseMouseMove(5 + warm, 5);
      canvas.RaisePaint(graphics);
    }

    var move = new MouseEventArgs(MouseButtons.None, 0, 0, 0);
    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var frame = 0; frame < 50; ++frame) {
      canvas.RaiseMouseMove(10 + (frame % 2), 5 + frame);
      canvas.RaisePaint(graphics);
    }

    var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    canvas.RaiseMouseUp(60, 55, MouseButtons.Middle);

    // The fake's own MouseEventArgs per move is the caller's, not the control's: allow exactly that.
    var perMove = MeasureMoveArgs();
    Assert.That(bytes, Is.LessThanOrEqualTo(50 * perMove));

    static long MeasureMoveArgs() {
      var start = GC.GetAllocatedBytesForCurrentThread();
      for (var i = 0; i < 100; ++i)
        GC.KeepAlive(new MouseEventArgs(MouseButtons.None, i, i, 0));

      return (GC.GetAllocatedBytesForCurrentThread() - start) / 100;
    }
  }

  [Test]
  public void HighlightPath_emphasizes_the_path_and_dims_the_rest() {
    var view = Create(out var canvas);
    var (a, output, b, input) = TwoNodes(view);
    var c = view.Nodes.Add("c", "Other", new PointF(20, 200));
    var edge = view.Edges.Add(output, input);

    view.HighlightPath([a, b], [edge]);
    var graphics = canvas.RaisePaint();

    var dimmed = graphics.Operations.Where(op => op.Contains(c.Title) || op.StartsWith("fillround")).ToList();
    Assert.Multiple(() => {
      Assert.That(a.IsHighlighted && b.IsHighlighted && edge.IsHighlighted, Is.True);
      Assert.That(c.IsHighlighted, Is.False);
      Assert.That(view.IsHighlightActive, Is.True);
      Assert.That(TitleColorAlpha(graphics, "Other"), Is.LessThan(255), "the rest is dimmed");
      Assert.That(TitleColorAlpha(graphics, "Source"), Is.EqualTo(255), "the path keeps full strength");
    });

    view.ClearHighlight();
    var plain = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(view.IsHighlightActive, Is.False);
      Assert.That(a.IsHighlighted, Is.False);
      Assert.That(TitleColorAlpha(plain, "Other"), Is.EqualTo(255));
    });
  }

  /// <summary>The alpha of the colour a title was drawn in, read from the recording ("text "T" #AARRGGBB …").</summary>
  private static int TitleColorAlpha(RecordingGraphics graphics, string title) {
    var op = graphics.Operations.First(o => o.StartsWith($"text \"{title}\""));
    var hex = op.Split(' ')[2];
    return hex.Length == 9 ? Convert.ToInt32(hex.Substring(1, 2), 16) : 255;
  }

  [Test]
  public void Edges_draw_with_arrowheads_and_labels_in_every_routing() {
    foreach (var routing in Enum.GetValues<GraphEdgeRouting>()) {
      var view = Create(out var canvas);
      var (_, output, _, input) = TwoNodes(view);
      var edge = view.Edges.Add(output, input);
      edge.Label = "flows";
      edge.Arrowheads = GraphArrowheads.Both;
      view.EdgeRouting = routing;

      var graphics = canvas.RaisePaint();

      Assert.Multiple(() => {
        Assert.That(graphics.Operations.Count(op => op.StartsWith("fillpoly")), Is.GreaterThanOrEqualTo(2), $"{routing}: two arrowheads");
        Assert.That(graphics.TextDraws.Any(t => t.Text == "flows"), Is.True, $"{routing}: the label");
        Assert.That(graphics.StayedInBounds, Is.True);
      });
    }
  }

  [Test]
  public void A_routed_edge_passes_through_its_bend_points() {
    var view = Create(out _);
    var (_, output, _, input) = TwoNodes(view);
    var edge = view.Edges.Add(output, input);
    edge.Route = [new PointF(250, 300)];
    view.EdgeRouting = GraphEdgeRouting.Straight;

    var hit = view.HitTest(At(view, new PointF(250, 300)));

    Assert.That(hit.Edge, Is.SameAs(edge));
  }

  [Test]
  public void Text_disappears_when_zoomed_far_out() {
    var view = Create(out var canvas);
    TwoNodes(view);
    view.Zoom = 0.1;

    var graphics = canvas.RaisePaint();

    Assert.That(graphics.TextDraws, Is.Empty);
  }

  // ---- groups ----

  [Test]
  public void A_collapsed_group_hides_its_members_and_its_box_takes_their_edges() {
    var view = Create(out var canvas);
    var (a, output, b, input) = TwoNodes(view);
    var c = view.Nodes.Add("c", "Inside too", new PointF(400, 150));
    var group = view.Groups.Add("g", "Cluster");
    b.Group = group;
    c.Group = group;
    view.Edges.Add(output, input);
    var expanded = group.Bounds;

    group.IsCollapsed = true;
    var graphics = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(expanded.Contains(b.Bounds) && expanded.Contains(c.Bounds), Is.True, "the frame encloses its members");
      Assert.That(b.IsVisible || c.IsVisible, Is.False);
      Assert.That(a.IsVisible, Is.True);
      Assert.That(graphics.TextDraws.Any(t => t.Text == "Sink"), Is.False);
      Assert.That(graphics.TextDraws.Any(t => t.Text == "Cluster"), Is.True);
      Assert.That(view.HitTest(At(view, new PointF(group.Bounds.X + 60, group.Bounds.Y + 30))).Group, Is.SameAs(group));
    });
  }

  [Test]
  public void The_header_chevron_toggles_a_group() {
    var view = Create(out var canvas);
    var node = view.Nodes.Add("a", "A", new PointF(100, 100));
    var group = view.Groups.Add("g", "Group");
    node.Group = group;
    var frame = group.Bounds;

    Click(canvas, At(view, new PointF(frame.X + 8, frame.Y + 10)));
    Assert.That(group.IsCollapsed, Is.True);

    var box = group.Bounds;
    Click(canvas, At(view, new PointF(box.X + 8, box.Y + 10)));
    Assert.That(group.IsCollapsed, Is.False);
  }

  [Test]
  public void Nested_group_frames_enclose_their_child_frames() {
    var view = Create(out _);
    var node = view.Nodes.Add("a", "A", new PointF(100, 100));
    var outer = view.Groups.Add("o", "Outer");
    var inner = view.Groups.Add("i", "Inner", outer);
    node.Group = inner;

    Assert.Multiple(() => {
      Assert.That(outer.Bounds.Contains(inner.Bounds), Is.True);
      Assert.That(inner.Bounds.Contains(node.Bounds), Is.True);
    });

    outer.IsCollapsed = true;
    Assert.That(node.IsVisible, Is.False);
  }

  // ---- keyboard, activation ----

  [Test]
  public void Arrow_keys_follow_edges_and_Enter_activates() {
    var view = Create(out var canvas);
    var left = view.Nodes.Add("l", "Left", new PointF(0, 200));
    var middle = view.Nodes.Add("m", "Middle", new PointF(300, 200));
    var right = view.Nodes.Add("r", "Right", new PointF(600, 200));
    var below = view.Nodes.Add("d", "Below", new PointF(300, 400));
    var unrelated = view.Nodes.Add("u", "Unrelated", new PointF(450, 200));
    view.Edges.Add(left, middle);
    view.Edges.Add(middle, right);
    view.Edges.Add(middle, below);
    GraphNode? activated = null;
    view.NodeActivated += (_, e) => activated = e.Node;
    view.FocusedNode = middle;

    canvas.RaiseKeyDown(Keys.Right);
    Assert.That(view.FocusedNode, Is.SameAs(right), "the edge neighbour, not the closer unconnected node");
    Assert.That(view.SelectedNodes, Is.EqualTo(new[] { right }));

    canvas.RaiseKeyDown(Keys.Left);
    canvas.RaiseKeyDown(Keys.Down);
    Assert.That(view.FocusedNode, Is.SameAs(below));

    canvas.RaiseKeyDown(Keys.Down);
    Assert.That(view.FocusedNode, Is.SameAs(below), "no neighbour further down");

    canvas.RaiseKeyDown(Keys.Enter);
    Assert.That(activated, Is.SameAs(below));
    Assert.That(unrelated.Selected, Is.False);
  }

  [Test]
  public void Double_clicking_a_node_activates_it() {
    var view = Create(out var canvas);
    var (a, _, _, _) = TwoNodes(view);
    GraphNode? activated = null;
    view.NodeActivated += (_, e) => activated = e.Node;
    var at = At(view, new PointF(a.Position.X + 60, a.Position.Y + 10));

    Click(canvas, at);
    Click(canvas, at);

    Assert.That(activated, Is.SameAs(a));
  }

  [Test]
  public void Right_click_selects_the_item_under_the_pointer_for_the_context_menu() {
    var view = Create(out var canvas);
    var (a, _, b, _) = TwoNodes(view);
    a.Selected = true;

    canvas.RaiseMouseDown(At(view, new PointF(b.Position.X + 60, b.Position.Y + 10)).X, At(view, new PointF(b.Position.X + 60, b.Position.Y + 10)).Y, MouseButtons.Right);

    Assert.That(view.SelectedNodes, Is.EqualTo(new[] { b }));
  }

  [Test]
  public void Hover_tips_name_the_port_and_its_type() {
    var view = Create(out var canvas);
    var (a, output, _, _) = TwoNodes(view, "int");
    a.ToolTipText = "the source";
    var port = At(view, a.GetPortLocation(output));

    canvas.RaiseMouseMove(port.X, port.Y);
    Assert.That(view.CurrentToolTipText, Is.EqualTo("value: int"));

    var body = At(view, new PointF(a.Position.X + 60, a.Position.Y + 10));
    canvas.RaiseMouseMove(body.X, body.Y);
    Assert.That(view.CurrentToolTipText, Is.EqualTo("the source"));
  }

  // ---- layout ----

  private sealed class RecordingLayout : IGraphLayout {
    public GraphLayoutGraph? Seen { get; private set; }

    public void Arrange(GraphLayoutGraph graph) {
      this.Seen = graph;
      for (var i = 0; i < graph.Nodes.Length; ++i)
        graph.Nodes[i].Position = new PointF(i * 300, 50);

      if (graph.Edges.Length > 0)
        graph.Edges[0].Route = [new PointF(150, 400)];
    }
  }

  [Test]
  public void ApplyGraphLayout_hands_sizes_ports_and_groups_to_the_layout_and_adopts_its_answer() {
    var view = Create(out _);
    var (a, output, b, input) = TwoNodes(view);
    var group = view.Groups.Add("g", "G");
    b.Group = group;
    var edge = view.Edges.Add(output, input);
    var layout = new RecordingLayout();

    view.ApplyGraphLayout();
    Assert.That(layout.Seen, Is.Null, "no layout, no change");

    view.GraphLayout = layout;
    view.ApplyGraphLayout();

    var seen = layout.Seen!;
    Assert.Multiple(() => {
      Assert.That(seen.Nodes.Select(n => n.Key), Is.EqualTo(new[] { "a", "b" }));
      Assert.That(seen.Nodes[0].Size, Is.EqualTo(a.Bounds.Size));
      Assert.That(seen.Nodes[1].Group, Is.Zero);
      Assert.That(seen.Groups.Single().Key, Is.EqualTo("g"));
      Assert.That(seen.Edges.Single().HasSourcePort, Is.True);
      Assert.That(seen.Edges.Single().SourceOffset, Is.EqualTo(new PointF(160, 34)));
      Assert.That(seen.Edges.Single().TargetOffset, Is.EqualTo(new PointF(0, 34)));
      Assert.That(a.Position, Is.EqualTo(new PointF(0, 50)));
      Assert.That(b.Position, Is.EqualTo(new PointF(300, 50)));
      Assert.That(edge.Route, Is.EqualTo(new[] { new PointF(150, 400) }));
    });
  }

  [Test]
  public void A_layout_graph_refuses_indices_outside_its_arrays() {
    Assert.Multiple(() => {
      Assert.That(() => new GraphLayoutGraph([new GraphLayoutNode()], [new GraphLayoutEdge { Source = 0, Target = 1 }]), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => new GraphLayoutGraph([new GraphLayoutNode { Group = 2 }], [], [new GraphLayoutGroup { Parent = -1 }]), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => new GraphLayoutGraph([new GraphLayoutNode { Group = -1 }], [], [new GraphLayoutGroup { Parent = 3 }]), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }
}
