using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using FastColoredTextBoxNS;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;
using FCTB = FastColoredTextBoxNS.FastColoredTextBox;
using Range = FastColoredTextBoxNS.Range;

namespace Hawkynt.NativeForms.Tests.FastColoredTextBoxPort;

/// <summary>
/// The text model of the FastColoredTextBox port: ranges and positions, editing, indentation, undo, events, text
/// sources and files behave as the original documents them (docs/PRD.md §7.11).
/// </summary>
[TestFixture]
internal sealed class EditorTextTests {
  [SetUp]
  public void Measure_with_the_headless_backend() => BackendRegistry.Register(new HeadlessBackend());

  [TearDown]
  public void Forget_the_backend() => BackendRegistry.Clear();

  private const string _Code = "class A {\n  int x = 1;\n  int y = 22;\n}";

  [Test]
  public void An_editor_made_without_a_backend_measures_once_it_is_shown() {
    BackendRegistry.Clear();
    var tb = new FCTB { Text = "a\nb" };
    var estimated = tb.CharWidth;

    BackendRegistry.Register(new HeadlessBackend());
    _ = new EditorHost(tb);

    Assert.That(estimated, Is.GreaterThan(0));
    Assert.That(tb.CharWidth, Is.EqualTo(7), "the headless backend's char width");
  }

  // ---- ranges and positions ----

  [Test]
  public void Ranges_give_their_text_length_and_places() {
    var tb = new EditorHost(_Code).Editor;
    var range = tb.GetRange(new Place(2, 1), new Place(5, 2));

    Assert.Multiple(() => {
      Assert.That(tb.LinesCount, Is.EqualTo(4));
      Assert.That(tb.GetLineLength(1), Is.EqualTo(12));
      Assert.That(tb.GetLineText(1), Is.EqualTo("  int x = 1;"));
      Assert.That(range.Text, Is.EqualTo("int x = 1;" + Environment.NewLine + "  int"));
      Assert.That(tb.PlaceToPosition(new Place(0, 1)), Is.EqualTo("class A {".Length + Environment.NewLine.Length));
      Assert.That(tb.PositionToPlace(tb.PlaceToPosition(new Place(3, 2))), Is.EqualTo(new Place(3, 2)));
      Assert.That(tb.Range.Text, Is.EqualTo(tb.Text));
    });
  }

  [Test]
  public void Searches_find_ranges_and_lines_by_pattern() {
    var tb = new EditorHost(_Code).Editor;

    Assert.Multiple(() => {
      Assert.That(tb.Range.GetRanges(@"\bint\b").Select(static r => r.Start), Is.EqualTo(new[] { new Place(2, 1), new Place(2, 2) }));
      Assert.That(tb.Range.GetRangesByLines(@"\d+", System.Text.RegularExpressions.RegexOptions.None).Select(static r => r.Text), Is.EqualTo(new[] { "1", "22" }));
      Assert.That(tb.FindLines("int", System.Text.RegularExpressions.RegexOptions.None), Is.EqualTo(new[] { 1, 2 }));
      Assert.That(new Range(tb, new Place(7, 1), new Place(7, 1)).GetFragment(@"\w").Text, Is.EqualTo("x"));
    });
  }

  [Test]
  public void Points_and_places_map_onto_the_grid_of_chars() {
    var tb = new EditorHost(_Code).Editor;
    var point = tb.PlaceToPoint(new Place(4, 2));

    Assert.Multiple(() => {
      Assert.That(tb.CharWidth, Is.GreaterThan(0));
      Assert.That(tb.PointToPlace(point), Is.EqualTo(new Place(4, 2)));
      Assert.That(tb.PlaceToPoint(new Place(5, 2)).X - point.X, Is.EqualTo(tb.CharWidth));
      Assert.That(tb.PlaceToPoint(new Place(4, 3)).Y - point.Y, Is.EqualTo(tb.CharHeight));
      Assert.That(tb.VisibleRange.Start, Is.EqualTo(Place.Empty));
      Assert.That(tb.VisibleRange.End.iLine, Is.EqualTo(3));
    });
  }

  [Test]
  public void A_column_selection_gives_the_block_of_text() {
    var tb = new EditorHost("abcd\nefgh\nijkl").Editor;
    tb.Selection.ColumnSelectionMode = true;
    tb.Selection.Start = new Place(1, 0);
    tb.Selection.End = new Place(3, 2);

    Assert.That(tb.Selection.Text, Is.EqualTo(string.Join(Environment.NewLine, "bc", "fg", "jk")));
  }

  // ---- editing ----

  [Test]
  public void Typing_inserts_at_the_caret_and_undo_takes_it_back() {
    var host = new EditorHost("ab");
    var tb = host.Editor;
    tb.Selection.Start = new Place(1, 0);

    host.Type("xy");
    var typed = tb.Text;
    host.Type("\b");
    var erased = tb.Text;
    tb.Undo();

    Assert.Multiple(() => {
      Assert.That(typed, Is.EqualTo("axyb"));
      Assert.That(erased, Is.EqualTo("axb"));
      Assert.That(tb.Text, Is.EqualTo("axyb"));
      Assert.That(tb.IsChanged, Is.True);
      Assert.That(tb.RedoEnabled, Is.True);
    });
  }

  [Test]
  public void Arrow_keys_move_the_caret_and_shift_selects() {
    var host = new EditorHost("one two\nthree");
    var tb = host.Editor;

    host.Press(Keys.Right, KeyModifiers.Control);
    var word = tb.Selection.Start;
    host.Press(Keys.End, KeyModifiers.Shift);
    var selected = tb.SelectedText;
    host.Press(Keys.Down);

    Assert.Multiple(() => {
      Assert.That(word.iChar, Is.GreaterThan(0).And.LessThanOrEqualTo(4));
      Assert.That(selected, Is.EqualTo("one two"[word.iChar..]));
      Assert.That(tb.Selection.Start.iLine, Is.EqualTo(1));
    });
  }

  [Test]
  public void Text_and_styles_are_inserted_and_appended() {
    var tb = new EditorHost("b").Editor;
    var style = new TextStyle(WinForms.Drawing.Brushes.Red, null, Drawing.FontStyle.Bold);

    tb.GoHome();
    tb.InsertText("a", style);
    tb.AppendText("c", style);

    Assert.Multiple(() => {
      Assert.That(tb.Text, Is.EqualTo("abc"));
      Assert.That(tb.GetStyleIndex(style), Is.GreaterThanOrEqualTo(0));
      Assert.That(tb[0][0].style, Is.EqualTo(tb.GetStyleIndexMask([style])));
      Assert.That(tb[0][1].style, Is.EqualTo(StyleIndex.None));
      Assert.That(tb[0][2].style, Is.EqualTo(tb.GetStyleIndexMask([style])));
    });
  }

  [Test]
  public void Lines_are_removed_moved_and_prefixed() {
    var tb = new EditorHost("a\nb\nc\nd").Editor;

    tb.RemoveLines([1]);
    var removed = tb.Text;
    tb.Selection = new Range(tb, 0, 0, 1, 1);
    tb.InsertLinePrefix("//");
    var prefixed = tb.Text;
    tb.RemoveLinePrefix("//");

    var line = Environment.NewLine;
    Assert.Multiple(() => {
      Assert.That(removed, Is.EqualTo($"a{line}c{line}d"));
      Assert.That(prefixed, Is.EqualTo($"//a{line}//c{line}d"));
      Assert.That(tb.Text, Is.EqualTo($"a{line}c{line}d"));
    });
  }

  [Test]
  public void One_auto_undo_group_is_undone_at_once() {
    var tb = new EditorHost("").Editor;

    tb.BeginAutoUndo();
    tb.InsertText("a");
    tb.InsertText("b\n");
    tb.InsertText("c");
    tb.EndAutoUndo();
    tb.Undo();

    Assert.That(tb.Text, Is.Empty);
    tb.Redo();
    Assert.That(tb.Text, Is.EqualTo("ab" + Environment.NewLine + "c"));
  }

  [Test]
  public void Enter_after_a_brace_indents_by_the_language() {
    var host = new EditorHost(new FCTB { Language = Language.CSharp, Text = "class A {" });
    host.Editor.GoEnd();

    host.Press(Keys.Enter);
    host.Type("\r");
    host.Type("x");

    Assert.That(host.Editor.Lines, Is.EqualTo(new[] { "class A {", "    x" }));
  }

  [Test]
  public void An_app_answers_AutoIndentNeeded_itself() {
    var tb = new FCTB { Text = "begin\nx\nend" };
    tb.AutoIndentNeeded += static (_, e) => {
      if (e.LineText.Trim() == "begin")
        e.ShiftNextLines = e.TabLength;
      if (e.LineText.Trim() == "end") {
        e.Shift = -e.TabLength;
        e.ShiftNextLines = -e.TabLength;
      }
    };
    _ = new EditorHost(tb);
    tb.SelectAll();

    tb.DoAutoIndent();

    Assert.That(tb.Lines, Is.EqualTo(new[] { "begin", "    x", "end" }));
  }

  [Test]
  public void Tab_and_shift_tab_change_the_indent_of_the_selected_lines() {
    var host = new EditorHost("a\nb");
    host.Editor.SelectAll();

    host.Editor.IncreaseIndent();
    var more = host.Editor.Lines.ToArray();
    host.Editor.DecreaseIndent();

    Assert.That(more, Is.EqualTo(new[] { "    a", "    b" }));
    Assert.That(host.Editor.Lines, Is.EqualTo(new[] { "a", "b" }));
  }

  [Test]
  public void Brackets_close_themselves_when_asked() {
    var host = new EditorHost(new FCTB { AutoCompleteBrackets = true });

    host.Type("(");

    Assert.That(host.Editor.Text, Is.EqualTo("()"));
    Assert.That(host.Editor.Selection.Start.iChar, Is.EqualTo(1));
  }

  [Test]
  public void Replace_mode_overwrites_the_next_char() {
    var host = new EditorHost("abc");

    host.Press(Keys.Insert);
    host.Type("x");

    Assert.That(host.Editor.Text, Is.EqualTo("xbc"));
  }

  [Test]
  public void The_clipboard_gets_the_selection_and_gives_the_text() {
    var backend = new HeadlessBackend();
    var tb = new FCTB { Text = "abc", Bounds = new(0, 0, 200, 100) };
    var form = new Form();
    form.Controls.Add(tb);
    backend.RunAction = () => {
      tb.Selection = new Range(tb, 0, 0, 2, 0);
      tb.Copy();
      backend.ClipboardText = backend.ClipboardTexts.LastOrDefault() + "!";
      tb.Paste();
    };

    Application.Run(form, backend);

    Assert.That(backend.ClipboardTexts, Does.Contain("ab"));
    Assert.That(tb.Text, Does.StartWith("ab").And.EndWith("c"));
  }

  [Test]
  public void Macros_play_the_recorded_keys_again() {
    var host = new EditorHost("");
    var macros = host.Editor.MacrosManager;

    macros.IsRecording = true;
    host.Type("ab");
    macros.IsRecording = false;
    macros.ExecuteMacros();

    Assert.That(host.Editor.Text, Is.EqualTo("abab"));
    var copy = new MacrosManager(host.Editor) { Macros = macros.Macros };
    Assert.That(copy.Macros, Is.EqualTo(macros.Macros));
  }

  [Test]
  public void Hotkeys_are_read_from_and_written_to_text() {
    var tb = new FCTB { Hotkeys = "Ctrl+D=CommentSelected, Shift+F3=FindDialog, Del=DeleteCharRight" };

    Assert.Multiple(() => {
      Assert.That(tb.HotkeysMapping[Keys.Control | Keys.D], Is.EqualTo(FCTBAction.CommentSelected));
      Assert.That(tb.HotkeysMapping[Keys.Shift | Keys.F3], Is.EqualTo(FCTBAction.FindDialog));
      Assert.That(HotkeysMapping.Parse(tb.Hotkeys), Is.EqualTo(tb.HotkeysMapping));
    });

    var host = new EditorHost(tb);
    tb.CommentPrefix = "#";
    tb.Text = "x";
    host.Press(Keys.D, KeyModifiers.Control);
    Assert.That(tb.Text, Is.EqualTo("#x"));
  }

  [Test]
  public void Read_only_text_takes_no_input() {
    var host = new EditorHost("abc");
    host.Editor.ReadOnly = true;

    host.Type("x");
    host.Press(Keys.Delete);

    Assert.That(host.Editor.Text, Is.EqualTo("abc"));
  }

  // ---- events ----

  [Test]
  public void Changes_raise_their_events_at_once_and_delayed() {
    var tb = new FCTB { Text = "a" };
    var host = new EditorHost(tb);
    host.Tick();
    var log = new List<string>();
    tb.TextChanging += (_, e) => log.Add($"changing {e.InsertingText}");
    tb.TextChanged += (_, e) => log.Add($"changed {e.ChangedRange.Start.iLine}");
    tb.TextChangedDelayed += (_, _) => log.Add("changed delayed");
    tb.SelectionChanged += (_, _) => log.Add("selection");
    tb.SelectionChangedDelayed += (_, _) => log.Add("selection delayed");
    tb.LineInserted += (_, e) => log.Add($"inserted {e.Index}+{e.Count}");

    tb.GoEnd();
    log.Clear();
    tb.InsertText("b\nc");
    var atOnce = log.ToArray();
    log.Clear();
    host.Tick();

    Assert.Multiple(() => {
      Assert.That(atOnce, Does.Contain("changing b\nc"));
      Assert.That(atOnce, Does.Contain("changed 0"));
      Assert.That(atOnce, Does.Contain("inserted 1+1"));
      Assert.That(atOnce, Does.Not.Contain("changed delayed"));
      Assert.That(log, Does.Contain("changed delayed"));
      Assert.That(log, Does.Contain("selection delayed"));
    });
  }

  [Test]
  public void Removed_lines_are_reported_with_their_ids() {
    var tb = new EditorHost("a\nb\nc").Editor;
    var id = tb[1].UniqueId;
    LineRemovedEventArgs? removed = null;
    tb.LineRemoved += (_, e) => removed = e;

    tb.RemoveLines([1]);

    Assert.That(removed!.RemovedLineUniqueIds, Is.EqualTo(new[] { id }));
  }

  [Test]
  public void A_key_handled_in_KeyPressing_is_not_typed_and_custom_actions_are_raised() {
    var host = new EditorHost("");
    var actions = new List<FCTBAction>();
    host.Editor.KeyPressing += static (_, e) => e.Handled = e.KeyChar == 'x';
    host.Editor.CustomAction += (_, e) => actions.Add(e.Action);
    host.Editor.HotkeysMapping[Keys.F6] = FCTBAction.CustomAction3;

    host.Type("axb");
    host.Press(Keys.F6);

    Assert.That(host.Editor.Text, Is.EqualTo("ab"));
    Assert.That(actions, Is.EqualTo(new[] { FCTBAction.CustomAction3 }));
  }

  // ---- text source and files ----

  [Test]
  public void Two_editors_share_one_text() {
    var first = new EditorHost("abc").Editor;
    var second = new FCTB { SourceTextBox = first };
    var host = new EditorHost(second);

    host.Type("x");

    Assert.That(first.Text, Is.EqualTo("xabc"));
    Assert.That(second.HasSourceTextBox, Is.True);
  }

  [Test]
  public void Files_are_opened_bound_and_saved() {
    var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, "fctb-file.txt");
    File.WriteAllText(path, "one\r\ntwo\r\nthree", Encoding.UTF8);
    try {
      var tb = new EditorHost("").Editor;
      tb.OpenFile(path);
      var whole = tb.Lines.ToArray();
      tb.OpenBindingFile(path, Encoding.UTF8);
      var bound = (tb.LinesCount, tb[2].Text);
      tb.CloseBindingFile();
      tb.Text = "saved";
      tb.SaveToFile(path, Encoding.UTF8);

      Assert.Multiple(() => {
        Assert.That(whole, Is.EqualTo(new[] { "one", "two", "three" }));
        Assert.That(bound, Is.EqualTo((3, "three")));
        Assert.That(File.ReadAllText(path).Trim(), Is.EqualTo("saved"));
        Assert.That(tb.IsChanged, Is.False);
      });
    } finally {
      File.Delete(path);
    }
  }

  [Test]
  public void Encodings_are_recognized_by_their_marks() {
    Assert.That(EncodingDetector.DetectBOMBytes([0xFF, 0xFE, 65, 0]), Is.EqualTo(Encoding.Unicode));
    Assert.That(EncodingDetector.DetectBOMBytes([0xEF, 0xBB, 0xBF, 65]), Is.EqualTo(Encoding.UTF8));
    Assert.That(EncodingDetector.DetectBOMBytes([65, 66, 67, 68]), Is.Null);
  }

  [Test]
  public void Html_and_rtf_carry_the_styles() {
    var tb = new EditorHost("a<b").Editor;
    tb.GetRange(0, 1).SetStyle(new TextStyle(WinForms.Drawing.Brushes.Red, null, Drawing.FontStyle.Bold));

    Assert.Multiple(() => {
      Assert.That(tb.Html, Does.Contain("&lt;b").And.Contain("font-weight:bold"));
      Assert.That(tb.Rtf, Does.StartWith("{\\rtf").And.Contain("\\red255\\green0\\blue0"));
      Assert.That(new ExportToHTML { UseNbsp = false }.GetHtml(tb), Does.Contain("&lt;b"));
    });
  }
}
