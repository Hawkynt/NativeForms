using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #128: a <see cref="PropertyGridRow"/> carries an <see cref="PropertyGridRow.ErrorText"/> the grid
/// marks inline and spells out in the description strip; a commit its <see cref="PropertyGridRow.Validate"/>
/// rejects, or whose <see cref="PropertyGridRow.Set"/> throws, keeps the editor open on the rejected
/// text and records why.
/// </summary>
[TestFixture]
internal sealed class PropertyGridValidationTests {
  private const string _Marker = "fillellipse #FFE81123"; // GlyphRenderer.Warning
  private const int _WidthY = 33;                         // Misc header (0), Width (1), Other (2)
  private const int _OtherY = 55;

  private sealed class Model {
    public int Width = 1;
    public string Other = "o";
    public int SetCalls;
  }

  private static PropertyGrid Create(Model model, out HeadlessBackend backend, out HeadlessCanvasPeer canvas, Func<string, string?>? validate = null) {
    var grid = new PropertyGrid { Bounds = new(0, 0, 300, 300) };
    grid.AddRow(new PropertyGridRow("Width", () => model.Width.ToString(System.Globalization.CultureInfo.InvariantCulture), v => {
      ++model.SetCalls;
      var parsed = int.Parse(v, System.Globalization.CultureInfo.InvariantCulture);
      if (parsed <= 0)
        throw new ArgumentException("must be > 0");

      model.Width = parsed;
    }) { Description = "The width.", Validate = validate });
    grid.AddRow(new PropertyGridRow("Other", () => model.Other, v => model.Other = v));

    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return grid;
  }

  private static HeadlessTextBoxPeer EditWidth(HeadlessBackend backend, HeadlessCanvasPeer canvas, string text) {
    canvas.RaiseMouseDown(200, _WidthY);
    var editor = backend.Created.OfType<HeadlessTextBoxPeer>().Single();
    editor.SimulateUserInput(text);
    editor.SimulateKeyDown(Keys.Enter);
    return editor;
  }

  private static TextBox Editor(PropertyGrid grid) => grid.Controls.OfType<TextBox>().Single();

  [Test]
  public void ErrorText_and_Validate_are_null_by_default() {
    var row = new PropertyGridRow("A", () => "a");

    Assert.Multiple(() => {
      Assert.That(row.ErrorText, Is.Null);
      Assert.That(row.Validate, Is.Null);
    });
  }

  [Test]
  public void Given_no_error_then_no_marker_is_painted() {
    var grid = Create(new Model(), out _, out var canvas);

    Assert.That(canvas.RaisePaint().Operations.Exists(o => o.StartsWith(_Marker, StringComparison.Ordinal)), Is.False);
  }

  [Test]
  public void Given_a_Set_that_throws_when_the_user_commits_then_the_error_shows_and_the_value_is_unchanged() {
    var model = new Model();
    var grid = Create(model, out var backend, out var canvas);
    var changes = 0;
    grid.PropertyValueChanged += (_, _) => ++changes;

    EditWidth(backend, canvas, "-1");

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(model.Width, Is.EqualTo(1), "the value is unchanged");
      Assert.That(grid.Rows[0].ErrorText, Is.EqualTo("must be > 0"));
      Assert.That(Editor(grid).Visible, Is.True, "the editor stays open");
      Assert.That(Editor(grid).Text, Is.EqualTo("-1"), "with the rejected text");
      Assert.That(g.Operations.Exists(o => o.StartsWith(_Marker, StringComparison.Ordinal)), Is.True, "the row shows the marker");
      Assert.That(g.DrewText("must be > 0"), Is.True, "the description strip shows why");
      Assert.That(changes, Is.Zero);
    });
  }

  [Test]
  public void Given_that_error_when_a_later_commit_succeeds_then_the_marker_and_text_clear() {
    var model = new Model();
    var grid = Create(model, out var backend, out var canvas);
    var editor = EditWidth(backend, canvas, "-1");

    editor.SimulateUserInput("5");
    editor.SimulateKeyDown(Keys.Enter);

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(model.Width, Is.EqualTo(5));
      Assert.That(grid.Rows[0].ErrorText, Is.Null);
      Assert.That(Editor(grid).Visible, Is.False);
      Assert.That(g.Operations.Exists(o => o.StartsWith(_Marker, StringComparison.Ordinal)), Is.False);
      Assert.That(g.DrewText("must be > 0"), Is.False);
    });
  }

  [Test]
  public void Given_Validate_rejects_then_Set_is_not_called_and_the_error_shows() {
    var model = new Model();
    var grid = Create(model, out var backend, out var canvas, validate: v => v.Length > 3 ? "too long" : null);

    EditWidth(backend, canvas, "12345");

    Assert.Multiple(() => {
      Assert.That(model.SetCalls, Is.Zero);
      Assert.That(grid.Rows[0].ErrorText, Is.EqualTo("too long"));
      Assert.That(Editor(grid).Visible, Is.True);
      Assert.That(canvas.RaisePaint().DrewText("too long"), Is.True);
    });
  }

  [Test]
  public void Given_Validate_accepts_then_Set_runs() {
    var model = new Model();
    var grid = Create(model, out var backend, out var canvas, validate: v => v.Length > 3 ? "too long" : null);

    EditWidth(backend, canvas, "123");

    Assert.Multiple(() => {
      Assert.That(model.Width, Is.EqualTo(123));
      Assert.That(grid.Rows[0].ErrorText, Is.Null);
    });
  }

  [Test]
  public void Given_a_rejected_edit_when_Escape_cancels_then_the_editor_closes_and_the_error_it_caused_clears() {
    var model = new Model();
    var grid = Create(model, out var backend, out var canvas);
    var editor = EditWidth(backend, canvas, "-1");

    editor.SimulateKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(Editor(grid).Visible, Is.False);
      Assert.That(grid.Rows[0].ErrorText, Is.Null);
      Assert.That(model.Width, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_a_rejected_edit_when_another_row_is_clicked_then_the_editor_stays_on_the_rejected_row() {
    var model = new Model();
    var grid = Create(model, out var backend, out var canvas);
    EditWidth(backend, canvas, "-1");

    canvas.RaiseMouseDown(20, _OtherY);

    Assert.Multiple(() => {
      Assert.That(Editor(grid).Visible, Is.True);
      Assert.That(grid.SelectedRow, Is.SameAs(grid.Rows[0]));
    });
  }

  [Test]
  public void Given_an_application_set_ErrorText_then_the_marker_shows_and_the_strip_shows_it_only_while_selected() {
    var grid = Create(new Model(), out _, out var canvas);
    grid.Rows[1].ErrorText = "not allowed";

    var unselected = canvas.RaisePaint();
    grid.SelectedRow = grid.Rows[1];
    var selected = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(unselected.Operations.Exists(o => o.StartsWith(_Marker, StringComparison.Ordinal)), Is.True);
      Assert.That(unselected.DrewText("not allowed"), Is.False);
      Assert.That(selected.DrewText("not allowed"), Is.True);
    });
  }

  [Test]
  public void An_empty_ErrorText_is_no_error() {
    var grid = Create(new Model(), out _, out var canvas);
    grid.Rows[1].ErrorText = string.Empty;

    Assert.That(canvas.RaisePaint().Operations.Exists(o => o.StartsWith(_Marker, StringComparison.Ordinal)), Is.False);
  }

  [Test]
  public void Given_a_check_box_row_whose_Set_throws_when_toggled_then_the_exception_becomes_its_error() {
    var grid = new PropertyGrid { Bounds = new(0, 0, 300, 300) };
    grid.AddRow(new PropertyGridRow("Locked", () => "False", _ => throw new InvalidOperationException("read-only now")) { Editor = PropertyGridEditor.Boolean });
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();

    Assert.That(() => canvas.RaiseMouseDown(200, _WidthY), Throws.Nothing);
    Assert.That(grid.Rows[0].ErrorText, Is.EqualTo("read-only now"));
  }

  [Test]
  public void Given_a_typed_row_whose_setter_throws_then_the_reason_reaches_ErrorText() {
    var grid = new PropertyGrid { Bounds = new(0, 0, 300, 300) };
    var name = "ok";
    var row = grid.AddRow("Name", () => name, v => name = v.Length == 0 ? throw new ArgumentException("required") : v);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();

    EditWidth(backend, canvas, string.Empty);

    Assert.Multiple(() => {
      Assert.That(row.ErrorText, Is.EqualTo("required"));
      Assert.That(name, Is.EqualTo("ok"));
    });
  }
}
