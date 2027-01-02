using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The masked <see cref="PropertyGridEditor.Password"/> row and the <see cref="PropertyGridEditor.Custom"/>
/// row whose "…" button hands the value to application code (<see cref="PropertyGridRow.EditValue"/>).
/// </summary>
[TestFixture]
internal sealed class PropertyGridEditorKindTests {
  private const int _Width = 300;
  private const int _RowY = 22 + 5;  // the first property row, below its category header

  private static (PropertyGrid Grid, HeadlessBackend Backend, HeadlessCanvasPeer Canvas) Show(PropertyGridRow row) {
    var grid = new PropertyGrid { Bounds = new(0, 0, _Width, 300) };
    grid.AddRow(row);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, grid.Peer));
    return (grid, backend, canvas);
  }

  // --- Password ------------------------------------------------------------------------------------

  [Test]
  public void A_password_row_paints_a_mask_instead_of_the_value() {
    var secret = "hunter2";
    var (_, _, canvas) = Show(new PropertyGridRow("Password", () => secret, v => secret = v) { Editor = PropertyGridEditor.Password });

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.TextRects.Any(t => t.Text.Contains("hunter2")), Is.False);
      Assert.That(g.TextRects.Any(t => t.Text.Length > 0 && t.Text.All(c => c == '●')), Is.True);
    });
  }

  [TestCase("a")]
  [TestCase("a-much-longer-secret-value")]
  public void The_mask_does_not_reveal_the_length(string secret) {
    var (_, _, canvas) = Show(new PropertyGridRow("Password", () => secret, _ => { }) { Editor = PropertyGridEditor.Password });

    var mask = canvas.RaisePaint().TextRects.Single(t => t.Text.Length > 0 && t.Text.All(c => c == '●')).Text;

    Assert.That(mask, Has.Length.EqualTo(8));
  }

  [Test]
  public void An_empty_password_paints_no_mask() {
    var (_, _, canvas) = Show(new PropertyGridRow("Password", () => string.Empty, _ => { }) { Editor = PropertyGridEditor.Password });

    Assert.That(canvas.RaisePaint().TextRects.Any(t => t.Text.Contains('●')), Is.False);
  }

  [Test]
  public void Editing_a_password_row_uses_a_masked_editor_and_commits_the_typed_text() {
    var secret = "old";
    var (_, backend, canvas) = Show(new PropertyGridRow("Password", () => secret, v => secret = v) { Editor = PropertyGridEditor.Password });

    canvas.RaiseMouseDown(200, _RowY);
    var editor = backend.Created.OfType<HeadlessTextBoxPeer>().Single();
    var masked = editor.PasswordChar != '\0';
    editor.SimulateUserInput("new-secret");
    editor.SimulateKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(masked, Is.True);
      Assert.That(secret, Is.EqualTo("new-secret"));
    });
  }

  [Test]
  public void The_shared_editor_is_unmasked_again_for_a_text_row() {
    var secret = "s";
    var name = "n";
    var grid = new PropertyGrid { Bounds = new(0, 0, _Width, 300) };
    grid.AddRow(new PropertyGridRow("Password", () => secret, v => secret = v) { Editor = PropertyGridEditor.Password });
    grid.AddRow(new PropertyGridRow("Name", () => name, v => name = v));
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, grid.Peer));
    var editor = backend.Created.OfType<HeadlessTextBoxPeer>().Single();

    canvas.RaiseMouseDown(200, _RowY);
    editor.SimulateKeyDown(Keys.Escape);
    canvas.RaiseMouseDown(200, _RowY + 22);

    Assert.That(editor.PasswordChar, Is.EqualTo('\0'));
  }

  // --- Custom ----------------------------------------------------------------------------------------

  private static PropertyGridRow CustomRow(Func<string> get, Action<string> set, Func<string, string?>? editValue)
      => new("Folder", get, set) { Editor = PropertyGridEditor.Custom, EditValue = editValue };

  [Test]
  public void A_custom_row_paints_its_value_and_an_ellipsis_button() {
    var (_, _, canvas) = Show(CustomRow(() => @"C:\data", _ => { }, _ => null));

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.TextRects.Any(t => t.Text == @"C:\data"), Is.True);
      Assert.That(g.TextRects.Any(t => t.Text == "…"), Is.True);
    });
  }

  [Test]
  public void Clicking_the_ellipsis_hands_the_current_value_to_EditValue_and_commits_its_result() {
    var folder = @"C:\data";
    string? received = null;
    var changes = 0;
    var (grid, _, canvas) = Show(CustomRow(() => folder, v => folder = v, current => {
      received = current;
      return @"D:\other";
    }));
    grid.PropertyValueChanged += (_, _) => ++changes;

    canvas.RaiseMouseDown(_Width - 8, _RowY);

    Assert.Multiple(() => {
      Assert.That(received, Is.EqualTo(@"C:\data"));
      Assert.That(folder, Is.EqualTo(@"D:\other"));
      Assert.That(changes, Is.EqualTo(1));
    });
  }

  [Test]
  public void An_EditValue_that_returns_null_keeps_the_value() {
    var folder = @"C:\data";
    var (_, _, canvas) = Show(CustomRow(() => folder, v => folder = v, _ => null));

    canvas.RaiseMouseDown(_Width - 8, _RowY);

    Assert.That(folder, Is.EqualTo(@"C:\data"));
  }

  [Test]
  public void Clicking_the_text_part_of_a_custom_row_edits_it_as_text() {
    var folder = @"C:\data";
    var called = false;
    var (_, backend, canvas) = Show(CustomRow(() => folder, v => folder = v, _ => {
      called = true;
      return null;
    }));

    canvas.RaiseMouseDown(150, _RowY);
    var editor = backend.Created.OfType<HeadlessTextBoxPeer>().Single();
    editor.SimulateUserInput(@"E:\typed");
    editor.SimulateKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(called, Is.False);
      Assert.That(folder, Is.EqualTo(@"E:\typed"));
    });
  }

  [TestCase(Keys.F4, KeyModifiers.None, TestName = "F4 opens the custom editor")]
  [TestCase(Keys.Down, KeyModifiers.Alt, TestName = "Alt+Down opens the custom editor")]
  public void The_keyboard_opens_the_custom_editor_of_the_selected_row(Keys key, KeyModifiers modifiers) {
    var folder = @"C:\data";
    var (_, _, canvas) = Show(CustomRow(() => folder, v => folder = v, _ => @"F:\keyed"));
    canvas.RaiseMouseDown(20, _RowY); // select via the name cell

    canvas.RaiseKeyDown(key, modifiers);

    Assert.That(folder, Is.EqualTo(@"F:\keyed"));
  }

  [Test]
  public void A_custom_row_without_EditValue_paints_no_button_and_edits_as_text() {
    var folder = @"C:\data";
    var (_, backend, canvas) = Show(CustomRow(() => folder, v => folder = v, editValue: null));

    var g = canvas.RaisePaint();
    canvas.RaiseMouseDown(_Width - 8, _RowY);

    Assert.Multiple(() => {
      Assert.That(g.TextRects.Any(t => t.Text == "…"), Is.False);
      Assert.That(backend.Created.OfType<HeadlessTextBoxPeer>().Single().Visible, Is.True, "the click edits the text instead");
    });
  }

  [Test]
  public void A_read_only_custom_row_never_calls_EditValue() {
    var called = false;
    var (_, _, canvas) = Show(new PropertyGridRow("Folder", () => @"C:\data") {
      Editor = PropertyGridEditor.Custom,
      EditValue = _ => {
        called = true;
        return "x";
      },
    });

    canvas.RaiseMouseDown(_Width - 8, _RowY);

    Assert.That(called, Is.False);
  }
}
