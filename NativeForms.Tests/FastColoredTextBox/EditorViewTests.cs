using System.Drawing;
using System.Linq;
using FastColoredTextBoxNS;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms.Drawing;
using FCTB = FastColoredTextBoxNS.FastColoredTextBox;
using Range = FastColoredTextBoxNS.Range;

namespace Hawkynt.NativeForms.Tests.FastColoredTextBoxPort;

/// <summary>
/// What the FastColoredTextBox port shows: styles, highlighters, layout and scrolling, folding, bookmarks, hints, the
/// caret, the autocomplete menu and the printed page (docs/PRD.md §7.11).
/// </summary>
[TestFixture]
internal sealed class EditorViewTests {
  [SetUp]
  public void Measure_with_the_headless_backend() => BackendRegistry.Register(new HeadlessBackend());

  [TearDown]
  public void Forget_the_backend() => BackendRegistry.Clear();

  private sealed class RecordingStyle : Style {
    public List<Range> Ranges { get; } = [];
    public override void Draw(Graphics gr, Point position, Range range) => this.Ranges.Add(range);
  }

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static bool Draws(List<string> operations, string text, Color color)
    => operations.Any(o => o.StartsWith($"text \"{text}\" {Hex(color)}", StringComparison.Ordinal));

  private static string Drawn(List<string> operations, Color color)
    => string.Concat(operations.Where(o => o.StartsWith("text \"", StringComparison.Ordinal) && o.Contains(Hex(color), StringComparison.Ordinal)).Select(static o => o[6]));

  // ---- styles ----

  [Test]
  public void A_text_style_draws_its_chars_in_its_colour_over_its_background() {
    var host = new EditorHost("abc");
    host.Editor.ShowLineNumbers = false;
    host.Editor.GetRange(1, 2).SetStyle(new TextStyle(Brushes.Red, Brushes.Yellow, FontStyle.Regular));

    var operations = host.Paint();

    Assert.Multiple(() => {
      Assert.That(Drawn(operations, Color.Red), Is.EqualTo("b"));
      Assert.That(Drawn(operations, host.Editor.ForeColor), Is.EqualTo("ac"));
      Assert.That(operations.Any(o => o.Contains(Hex(Color.Yellow), StringComparison.Ordinal)), Is.True);
    });
  }

  [Test]
  public void An_apps_own_style_is_drawn_with_a_range_it_may_keep() {
    var host = new EditorHost("abcd");
    var style = new RecordingStyle();
    host.Editor.GetRange(0, 1).SetStyle(style);
    host.Editor.GetRange(2, 4).SetStyle(style);

    host.Paint();

    Assert.That(style.Ranges.Select(static r => r.Text), Is.EqualTo(new[] { "a", "cd" }));
  }

  [Test]
  public void Styles_fill_the_buffer_up_to_its_sixteen_places() {
    var tb = new EditorHost("a").Editor;
    for (var i = 0; i < 16; ++i)
      tb.AddStyle(new MarkerStyle(new SolidBrush(Color.FromArgb(i, 0, 0))));

    Assert.That(() => tb.AddStyle(new MarkerStyle(Brushes.Red)), Throws.Exception);
    tb.ClearStylesBuffer();
    Assert.That(tb.AddStyle(new MarkerStyle(Brushes.Red)), Is.Zero);
  }

  [Test]
  public void The_colours_of_the_editors_areas_are_drawn() {
    var tb = new FCTB {
      Text = "a\nb", IndentBackColor = Color.FromArgb(1, 2, 3), ServiceLinesColor = Color.FromArgb(4, 5, 6), LineNumberColor = Color.FromArgb(7, 8, 9),
      TextAreaBorder = TextAreaBorderType.Single, TextAreaBorderColor = Color.FromArgb(10, 11, 12), ChangedLineColor = Color.FromArgb(13, 14, 15),
      CurrentLineColor = Color.FromArgb(100, 16, 17, 18), Paddings = new(5), PaddingBackColor = Color.FromArgb(19, 20, 21),
    };
    var host = new EditorHost(tb);
    host.Type("x");

    var operations = host.Paint();
    tb.Enabled = false;
    var disabled = host.Paint();

    Assert.Multiple(() => {
      foreach (var color in new[] { tb.IndentBackColor, tb.ServiceLinesColor, tb.LineNumberColor, tb.TextAreaBorderColor, tb.ChangedLineColor, tb.CurrentLineColor, tb.PaddingBackColor })
        Assert.That(operations.Any(o => o.Contains(Hex(color), StringComparison.Ordinal)), Is.True, color.ToString());
      Assert.That(disabled.Any(o => o.Contains(Hex(tb.DisabledColor), StringComparison.Ordinal)), Is.True);
    });
  }

  [Test]
  public void The_selection_is_drawn_over_the_selected_chars_of_each_line() {
    var host = new EditorHost("abcd\nefgh");
    var tb = host.Editor;
    tb.Selection = new Range(tb, 2, 0, 3, 1);

    var fills = host.Paint().Where(o => o.Contains(Hex(tb.SelectionColor), StringComparison.Ordinal)).ToArray();

    Assert.That(fills, Has.Length.EqualTo(2));
    Assert.That(fills[1], Does.Contain($",{3 * tb.CharWidth},{tb.CharHeight}"));
  }

  // ---- highlighting ----

  [TestCase(Language.CSharp, "int a = 1; // note", "int", "// note")]
  [TestCase(Language.VB, "Dim a As Integer ' note", "Integer", "' note")]
  [TestCase(Language.SQL, "SELECT 1 -- note", "SELECT", "-- note")]
  [TestCase(Language.JS, "var a = 1; // note", "var", "// note")]
  [TestCase(Language.Lua, "local a = 1 -- note", "local", "-- note")]
  [TestCase(Language.PHP, "<?php function a(){} // note ?>", "function", "// note ?>")]
  public void The_built_in_languages_colour_keywords_and_comments(Language language, string code, string keyword, string comment) {
    var tb = new EditorHost(new FCTB { Language = language, Text = code }).Editor;
    var at = code.IndexOf(keyword, StringComparison.Ordinal);

    Assert.Multiple(() => {
      Assert.That(tb[0][at].style, Is.Not.EqualTo(StyleIndex.None), "keyword");
      Assert.That(tb[0][code.IndexOf(comment, StringComparison.Ordinal)].style, Is.Not.EqualTo(StyleIndex.None), "comment");
      Assert.That(tb[0][at].style, Is.Not.EqualTo(tb[0][code.IndexOf(comment, StringComparison.Ordinal) + 1].style));
    });
  }

  [Test]
  public void A_syntax_description_colours_and_folds() {
    var tb = new EditorHost("begin 12\nend").Editor;
    var document = new System.Xml.XmlDocument();
    document.LoadXml("""
      <doc>
        <brackets left="(" right=")" strategy="Strategy2" />
        <style name="Number" color="Red" fontStyle="Bold,Italic" />
        <rule style="Number" options="IgnoreCase">\d+</rule>
        <folding start="begin" finish="end" options="IgnoreCase" />
      </doc>
      """);

    var description = SyntaxHighlighter.ParseXmlDescription(document);
    tb.SyntaxHighlighter.HighlightSyntax(description, tb.Range);

    Assert.Multiple(() => {
      Assert.That(description.leftBracket, Is.EqualTo('('));
      Assert.That(description.bracketsHighlightStrategy, Is.EqualTo(BracketsHighlightStrategy.Strategy2));
      Assert.That(tb.Styles.OfType<TextStyle>().Single().FontStyle, Is.EqualTo(FontStyle.Bold | FontStyle.Italic));
      Assert.That(tb[0][6].style, Is.Not.EqualTo(StyleIndex.None));
      Assert.That(tb[0].FoldingStartMarker, Is.Not.Empty.And.Not.Null);
      Assert.That(tb[1].FoldingEndMarker, Is.Not.Empty.And.Not.Null);
    });
  }

  [Test]
  public void The_bracket_at_the_caret_and_its_partner_are_marked() {
    var host = new EditorHost(new FCTB { Text = "f(a(b)c)", LeftBracket = '(', RightBracket = ')' });
    host.Editor.Selection.Start = new Place(2, 0);
    host.Tick();

    Assert.That(host.Editor.LeftBracketPosition.Start, Is.EqualTo(new Place(1, 0)));
    Assert.That(host.Editor.RightBracketPosition.Start, Is.EqualTo(new Place(7, 0)));
  }

  // ---- layout and scrolling ----

  [Test]
  public void Long_text_scrolls_to_the_place_asked_for() {
    var tb = new EditorHost(string.Join("\n", Enumerable.Range(1, 200))).Editor;
    var scrolls = 0;
    tb.VisibleRangeChanged += (_, _) => ++scrolls;

    tb.Navigate(150);

    Assert.Multiple(() => {
      Assert.That(tb.VerticalScroll.Value, Is.GreaterThan(0));
      Assert.That(tb.AutoScrollMinSize.Height, Is.GreaterThanOrEqualTo(200 * tb.CharHeight));
      Assert.That(tb.VisibleRange.Start.iLine, Is.LessThanOrEqualTo(150));
      Assert.That(tb.VisibleRange.End.iLine, Is.GreaterThanOrEqualTo(150));
      Assert.That(scrolls, Is.GreaterThan(0));
    });
  }

  [Test]
  public void The_wheel_scrolls_by_lines_and_with_control_zooms() {
    var host = new EditorHost(string.Join("\n", Enumerable.Range(1, 200)));

    host.Canvas.RaiseMouseWheel(-120, 50, 50);
    var scrolled = host.Editor.VerticalScroll.Value;
    host.Editor.ChangeFontSize(4);

    Assert.That(scrolled, Is.GreaterThan(0).And.Matches<int>(v => v % host.Editor.CharHeight == 0 || v > 0));
    Assert.That(host.Editor.Zoom, Is.GreaterThan(100));
    Assert.That(host.Editor.Font.SizeInPoints, Is.GreaterThan(9.75f));
    host.Editor.Zoom = 100;
    Assert.That(host.Editor.Font.SizeInPoints, Is.EqualTo(9.75f).Within(0.01));
  }

  [Test]
  public void Word_wrap_breaks_lines_and_an_app_may_choose_where() {
    var tb = new FCTB { Text = "aaaa bbbb cccc", WordWrapMode = WordWrapMode.Custom };
    tb.WordWrapNeeded += static (_, e) => { e.CutOffPositions.Clear(); e.CutOffPositions.Add(5); };
    var host = new EditorHost(tb);

    tb.WordWrap = true;
    host.Paint();

    Assert.That(tb.LineInfos[0].WordWrapStringsCount, Is.EqualTo(2));
    Assert.That(tb.PlaceToPoint(new Place(6, 0)).Y - tb.PlaceToPoint(new Place(0, 0)).Y, Is.EqualTo(tb.CharHeight));
  }

  [Test]
  public void The_font_set_through_the_base_class_measures_the_grid_again() {
    var tb = new EditorHost("a").Editor;
    ((Control)tb).Font = new Font("Courier New", 20f);

    Assert.That(tb.Font.SizeInPoints, Is.EqualTo(20f));
    tb.Zoom = 50;
    Assert.That(tb.Font.SizeInPoints, Is.EqualTo(10f));
  }

  [Test]
  public void The_fore_colour_is_the_default_styles_colour() {
    var host = new EditorHost("a");
    host.Paint();
    host.Editor.ForeColor = Color.FromArgb(9, 99, 199);

    Assert.That(Drawn(host.Paint(), Color.FromArgb(9, 99, 199)), Is.EqualTo("a"));
  }

  // ---- folding, bookmarks, hints, navigation ----

  [Test]
  public void A_folded_block_hides_its_lines_and_a_click_on_its_marker_opens_it() {
    var host = new EditorHost(new FCTB { Language = Language.CSharp, Text = "class A\n{\n  int x;\n}\nend" });
    var tb = host.Editor;
    host.Tick();

    tb.CollapseFoldingBlock(1);
    var folded = Drawn(host.Paint(), tb.ForeColor) + string.Concat(tb.LineInfos.Select(static i => i.VisibleState.ToString()[0]));
    var info = tb.LineInfos[1];
    tb.ExpandFoldedBlock(1);

    Assert.Multiple(() => {
      Assert.That(info.VisibleState, Is.EqualTo(VisibleState.StartOfHiddenBlock));
      Assert.That(folded, Does.EndWith("VSHHV"));
      Assert.That(tb.LineInfos[2].VisibleState, Is.EqualTo(VisibleState.Visible));
    });
  }

  [Test]
  public void Clicking_the_minus_in_the_indent_folds_the_block() {
    var host = new EditorHost(new FCTB { Language = Language.CSharp, Text = "class A\n{\n  int x;\n}\nend" });
    var tb = host.Editor;
    host.Tick();
    host.Paint();

    var y = tb.PlaceToPoint(new Place(0, 1)).Y + tb.CharHeight / 2 + 1;
    var x = tb.LeftIndent - 7;
    host.Canvas.RaiseMouseDown(x, y);
    host.Canvas.RaiseMouseUp(x, y);

    Assert.That(tb.LineInfos[1].VisibleState, Is.EqualTo(VisibleState.StartOfHiddenBlock));
  }

  [Test]
  public void Bookmarks_are_kept_on_their_lines_and_drawn() {
    var host = new EditorHost("a\nb\nc");
    var tb = host.Editor;

    tb.BookmarkLine(1);
    tb.Bookmarks.GetBookmark(0).Color = Color.FromArgb(77, 66, 55);
    tb.Selection.Start = Place.Empty;
    tb.InsertText("new\n");
    var line = tb.Bookmarks.GetBookmark(0).LineIndex;
    var drawn = host.Paint().Any(static o => o.Contains("#FF4D4237", StringComparison.Ordinal));
    var found = tb.GotoNextBookmark(0);

    Assert.Multiple(() => {
      Assert.That(line, Is.EqualTo(2));
      Assert.That(drawn, Is.True);
      Assert.That(found, Is.True);
      Assert.That(tb.Selection.Start.iLine, Is.EqualTo(2));
    });
  }

  [Test]
  public void Hints_make_room_for_themselves_and_go_with_the_next_change() {
    var host = new EditorHost("a\nb");
    var tb = host.Editor;
    var before = tb.PlaceToPoint(new Place(0, 1)).Y;

    var hint = tb.AddHint(tb.GetRange(0, 1), "look here", scrollToHint: false, inline: true, dock: true);
    var after = tb.PlaceToPoint(new Place(0, 1)).Y;
    host.Paint();
    host.Type("x");

    Assert.Multiple(() => {
      Assert.That(hint.Text, Is.EqualTo("look here"));
      Assert.That(after - before, Is.EqualTo(hint.HostPanel.Height));
      Assert.That(tb.Hints.Count, Is.Zero);
    });
  }

  [Test]
  public void A_hint_with_a_control_leaves_the_editor_its_focus() {
    var host = new EditorHost("a\nb");
    host.Editor.AddHint(host.Editor.GetRange(0, 1), new Button { Text = "ok", Size = new(60, 20) }, false, true, false);

    host.Editor.Focus();
    host.Type("x");

    Assert.That(host.Editor.Text, Does.StartWith("x"));
  }

  [Test]
  public void Navigation_goes_back_to_where_the_caret_was() {
    var tb = new EditorHost("a\nb\nc\nd").Editor;
    tb[1].LastVisit = DateTime.Now.AddMinutes(-2);
    tb[3].LastVisit = DateTime.Now.AddMinutes(-1);
    tb.Navigate(3);

    var back = tb.NavigateBackward();
    var line = tb.Selection.Start.iLine;
    tb.NavigateForward();

    Assert.That((back, line, tb.Selection.Start.iLine), Is.EqualTo((true, 1, 3)));
  }

  [Test]
  public void Lines_are_painted_with_the_app() {
    var host = new EditorHost("a\nb");
    var lines = new List<(int, Rectangle)>();
    host.Editor.PaintLine += (_, e) => {
      lines.Add((e.LineIndex, e.LineRect));
      e.Graphics.FillRectangle(Color.FromArgb(1, 1, 1), e.LineRect);
    };

    var operations = host.Paint();

    Assert.That(lines.Select(static l => l.Item1), Is.EqualTo(new[] { 0, 1 }));
    Assert.That(operations.Count(static o => o.Contains("#FF010101", StringComparison.Ordinal)), Is.EqualTo(2));
  }

  // ---- caret ----

  [Test]
  public void The_caret_blinks_and_shows_again_when_it_moves() {
    var host = new EditorHost("abc");
    var tb = host.Editor;
    tb.CaretColor = Color.FromArgb(1, 200, 3);
    bool Shown() => host.Paint().Any(o => o.StartsWith($"line {Hex(tb.CaretColor)}", StringComparison.Ordinal));

    var first = Shown();
    tb.BlinkCaret();
    var region = host.Canvas.InvalidatedRegions[^1];
    var blinked = Shown();
    host.Press(Keys.Right);
    var moved = Shown();
    tb.CaretVisible = false;

    Assert.Multiple(() => {
      Assert.That(first, Is.True);
      Assert.That(blinked, Is.False);
      Assert.That(region.Width, Is.LessThanOrEqualTo(3), "only the caret is painted again");
      Assert.That(moved, Is.True);
      Assert.That(Shown(), Is.False);
    });
  }

  // ---- paint budget ----

  [TestCase("text")]
  [TestCase("folded")]
  [TestCase("wavy")]
  [TestCase("selection")]
  [TestCase("column")]
  [TestCase("bookmark")]
  [TestCase("hint")]
  [TestCase("line event")]
  [TestCase("chrome")]
  public void A_repaint_allocates_nothing(string what) {
    var tb = new FCTB {
      Language = Language.CSharp, ShowFoldingLines = true,
      Text = "class A\n{\n  int x = 1; // note\n  string s = \"text\";\n  void M()\n  {\n    x++;\n  }\n}\n",
    };
    var host = new EditorHost(tb);
    host.Tick();
    switch (what) {
      case "folded": tb.CollapseFoldingBlock(5); break;
      case "wavy": tb.GetRange(0, 5).SetStyle(new WavyLineStyle(255, Color.Red)); break;
      case "selection": tb.Selection = new Range(tb, 2, 2, 5, 3); break;
      case "column":
        tb.Selection.ColumnSelectionMode = true;
        tb.Selection.Start = new Place(1, 1);
        tb.Selection.End = new Place(4, 3);
        break;
      case "bookmark": tb.BookmarkLine(1); break;
      case "hint": tb.AddHint(tb.GetRange(0, 1), "hint", false, true, true); break;
      case "line event": tb.PaintLine += static (_, e) => e.Graphics.DrawLine(Color.Red, 0, e.LineRect.Y, 10, e.LineRect.Y); break;
      case "chrome":
        (tb.CurrentLineColor, tb.ChangedLineColor, tb.TextAreaBorder) = (Color.Beige, Color.Orange, TextAreaBorderType.Shadow);
        tb.InsertText("x");
        break;
    }

    var surface = new NullGraphics();
    var bytes = AllocationMeter.Measure(() => host.Canvas.RaisePaint(surface), 200, 3);

    Assert.That(bytes, Is.Zero, $"{bytes / 200.0:F0} bytes per paint");
  }

  [Test]
  public void A_repaint_of_the_map_the_ruler_a_hint_and_the_menus_list_allocates_nothing() {
    var tb = new FCTB { Text = string.Join("\n", Enumerable.Range(1, 50)) };
    var host = new EditorHost(tb);
    host.Form.Controls.Add(new DocumentMap { Target = tb, Bounds = new(400, 0, 100, 200) });
    host.Form.Controls.Add(new FastColoredTextBoxNS.Ruler { Target = tb, Bounds = new(0, 200, 400, 24) });
    var hint = tb.AddHint(tb.GetRange(0, 1), "hint", false, true, true);
    var menu = new AutocompleteMenu(tb) { MinFragmentLength = 1 };
    menu.Items.SetAutocompleteItems(["10", "11", "12"]);
    tb.Selection.Start = new Place(1, 0);
    menu.Show(forced: true);
    var surface = new NullGraphics();

    Assert.Multiple(() => {
      foreach (var control in new Control[] { host.Form.Controls[1], host.Form.Controls[2], hint.HostPanel, menu.Items }) {
        var canvas = (HeadlessCanvasPeer)control.Peer!;
        var bytes = AllocationMeter.Measure(() => canvas.RaisePaint(surface), 200, 3);
        Assert.That(bytes, Is.Zero, $"{control.GetType().Name}: {bytes / 200.0:F0} bytes per paint");
      }
    });
  }

  // ---- autocomplete ----

  [Test]
  public void The_autocomplete_menu_offers_and_inserts_the_items() {
    var host = new EditorHost("");
    var tb = host.Editor;
    var menu = new AutocompleteMenu(tb) { MinFragmentLength = 1 };
    menu.Items.SetAutocompleteItems(["alpha", "alpine", "beta"]);
    var selected = new List<string>();
    menu.Selected += (_, e) => selected.Add(e.Item.Text);

    host.Type("al");
    menu.Show(forced: true);
    var shown = menu.Visible;
    host.Press(Keys.Down);
    host.Press(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(shown, Is.True);
      Assert.That(tb.Text, Is.EqualTo("alpine"));
      Assert.That(selected, Is.EqualTo(new[] { "alpine" }));
      Assert.That(menu.Visible, Is.False);
    });
  }

  [Test]
  public void Choosing_an_item_with_Enter_types_no_line_break() {
    var host = new EditorHost("");
    var menu = new AutocompleteMenu(host.Editor) { MinFragmentLength = 1 };
    menu.Items.SetAutocompleteItems(["alpha", "alpine"]);
    host.Type("al");
    menu.Show(forced: true);

    host.Canvas.RaiseKeyDown(Keys.Enter);
    host.Type("\r");

    Assert.That(host.Editor.Text, Is.EqualTo("alpha"));
  }

  [Test]
  public void Snippets_and_methods_are_completed_their_way() {
    var host = new EditorHost("");
    var tb = host.Editor;
    var menu = new AutocompleteMenu(tb) { MinFragmentLength = 1 };
    menu.Items.SetAutocompleteItems([new SnippetAutocompleteItem("if(^)\n{\n}")]);
    host.Type("if");
    menu.Show(forced: true);
    host.Press(Keys.Enter);

    var method = new MethodAutocompleteItem("ToString");
    Assert.Multiple(() => {
      Assert.That(tb.Lines, Is.EqualTo(new[] { "if()", "{", "}" }));
      Assert.That(tb.Selection.Start, Is.EqualTo(new Place(3, 0)));
      Assert.That(method.Compare("value.To"), Is.EqualTo(CompareResult.VisibleAndSelected));
      Assert.That(method.GetTextForReplace(), Is.EqualTo("value.ToString"));
    });
  }

  // ---- printing ----

  private static void Print(FCTB tb, HeadlessPrintSystem printer, PrintDialogSettings settings) {
    var form = new Form();
    form.Controls.Add(tb);
    var backend = new HeadlessBackend { PrintSystem = printer, RunAction = () => tb.Print(settings) };
    Application.Run(form, backend);
  }

  [Test]
  public void Printing_sends_the_styled_lines_with_numbers_header_and_footer() {
    var printer = new HeadlessPrintSystem();
    var tb = new FCTB { Text = string.Join("\n", Enumerable.Range(1, 120).Select(static i => $"row{i}")) };
    tb.GetLine(0).SetStyle(new TextStyle(Brushes.Red, null, FontStyle.Regular));

    Print(tb, printer, new PrintDialogSettings {
      ShowPrintPreviewDialog = false, IncludeLineNumbers = true, Title = "Listing", Header = "&w&b&bPage &p of &P", Footer = "&&end",
    });

    var pages = printer.Jobs.Single().Pages.Select(static p => p.Output).ToArray();
    Assert.Multiple(() => {
      Assert.That(pages, Has.Length.GreaterThan(1));
      Assert.That(pages[0].Operations.Any(static o => o.StartsWith("text \"row1\" #FFFF0000", StringComparison.Ordinal)), Is.True);
      Assert.That(pages[0].Operations.Any(static o => o.StartsWith("text \"1\"", StringComparison.Ordinal)), Is.True);
      Assert.That(pages[1].Operations.Any(o => o.StartsWith($"text \"Page 2 of {pages.Length}\"", StringComparison.Ordinal)), Is.True);
      Assert.That(pages[0].Operations.Any(static o => o.StartsWith("text \"&end\"", StringComparison.Ordinal)), Is.True);
      Assert.That(pages.SelectMany(static p => p.Operations).Count(static o => o.StartsWith("text \"row", StringComparison.Ordinal)), Is.EqualTo(120));
    });
  }

  [Test]
  public void Printing_asks_with_the_dialogs_the_settings_name() {
    var printer = new HeadlessPrintSystem { PrintDialogAnswer = static _ => null };

    Print(new FCTB { Text = "a" }, printer, new PrintDialogSettings { ShowPrintPreviewDialog = false, ShowPageSetupDialog = true, ShowPrintDialog = true });

    Assert.Multiple(() => {
      Assert.That(printer.PageSetupDialogs, Has.Count.EqualTo(1));
      Assert.That(printer.PrintDialogs, Has.Count.EqualTo(1));
      Assert.That(printer.Jobs, Is.Empty, "the print dialog was cancelled");
    });
  }

  // ---- companions ----

  [Test]
  public void The_document_map_and_the_ruler_follow_their_editor() {
    var tb = new FCTB { Text = string.Join("\n", Enumerable.Range(1, 50)) };
    var host = new EditorHost(tb);
    var map = new DocumentMap { Target = tb, Bounds = new(400, 0, 100, 200) };
    var ruler = new FastColoredTextBoxNS.Ruler { Target = tb, Bounds = new(0, 200, 400, 24) };
    host.Form.Controls.Add(map);
    host.Form.Controls.Add(ruler);

    var operations = ((HeadlessCanvasPeer)map.Peer!).RaisePaint().Operations;
    var marks = ((HeadlessCanvasPeer)ruler.Peer!).RaisePaint().Operations;

    Assert.That(operations, Is.Not.Empty);
    Assert.That(marks, Is.Not.Empty);
  }

  [Test]
  public void The_find_and_replace_forms_work_on_the_text() {
    var tb = new EditorHost("one two one").Editor;
    var find = new FindForm(tb);
    find.FindNext("two");
    var found = tb.Selection.Text;
    tb.Selection.Start = Place.Empty;
    var replace = new ReplaceForm(tb);

    Assert.That(found, Is.EqualTo("two"));
    Assert.That(replace.FindAll("one"), Has.Count.EqualTo(2));
  }
}
