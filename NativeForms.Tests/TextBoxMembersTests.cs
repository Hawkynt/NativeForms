using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #444: the TextBox surface WinForms forms use — lines, wrapping, scroll bars, selection hiding, shortcuts,
/// the modified flag and the change events — buffered before realization and forwarded to the native widget.
/// </summary>
[TestFixture]
internal sealed class TextBoxMembersTests {
  private static HeadlessBackend Realize(params Control[] controls) {
    var backend = new HeadlessBackend();
    var form = new Form();
    foreach (var control in controls)
      form.Controls.Add(control);
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessTextBoxPeer PeerOf(HeadlessBackend backend, int index = 0)
      => backend.Created.OfType<HeadlessTextBoxPeer>().ElementAt(index);

  [Test]
  public void Lines_join_into_the_text_with_a_line_break() {
    var box = new TextBox { Multiline = true, Lines = ["a", "b"] };

    Assert.That(box.Text, Is.EqualTo("a\nb"));
  }

  [TestCase("", new string[0])]
  [TestCase("a", new[] { "a" })]
  [TestCase("a\nb", new[] { "a", "b" })]
  [TestCase("a\r\nb\rc", new[] { "a", "b", "c" })]
  [TestCase("a\n", new[] { "a", "" })]
  public void Lines_split_the_text_at_every_line_break(string text, string[] lines) {
    var box = new TextBox { Multiline = true, Text = text };

    Assert.That(box.Lines, Is.EqualTo(lines));
  }

  [Test]
  public void A_user_edit_sets_Modified_and_an_assignment_clears_it() {
    var box = new TextBox();
    var backend = Realize(box);
    var raised = 0;
    box.ModifiedChanged += (_, _) => ++raised;

    PeerOf(backend).SimulateUserInput("typed");
    Assert.Multiple(() => {
      Assert.That(box.Modified, Is.True);
      Assert.That(raised, Is.EqualTo(1));
    });

    PeerOf(backend).SimulateUserInput("typed more");
    Assert.That(raised, Is.EqualTo(1), "already modified");

    box.Text = "assigned";
    Assert.Multiple(() => {
      Assert.That(box.Modified, Is.False);
      Assert.That(raised, Is.EqualTo(2));
    });
  }

  [Test]
  public void AppendText_keeps_the_modified_flag() {
    var box = new TextBox { Modified = true };

    box.AppendText("more");

    Assert.That(box.Modified, Is.True);
  }

  [Test]
  public void WordWrap_ScrollBars_HideSelection_and_ShortcutsEnabled_default_to_WinForms_and_buffer_into_the_widget() {
    var plain = new TextBox();
    var box = new TextBox { Multiline = true, WordWrap = false, ScrollBars = ScrollBars.Both, HideSelection = false, ShortcutsEnabled = false };
    Assert.Multiple(() => {
      Assert.That((plain.WordWrap, plain.ScrollBars, plain.HideSelection, plain.ShortcutsEnabled), Is.EqualTo((true, ScrollBars.None, true, true)));
      Assert.That((box.WordWrap, box.ScrollBars, box.HideSelection, box.ShortcutsEnabled), Is.EqualTo((false, ScrollBars.Both, false, false)));
    });

    var backend = Realize(plain, box);
    var defaults = PeerOf(backend, 0);
    var peer = PeerOf(backend, 1);
    Assert.Multiple(() => {
      Assert.That(defaults.Calls, Has.None.StartsWith("wordWrap").And.None.StartsWith("hideSelection").And.None.StartsWith("shortcutsEnabled"));
      Assert.That((defaults.ScrollBars, defaults.ScrollBarsForced), Is.EqualTo((ScrollBars.None, true)));
      Assert.That((peer.WordWrap, peer.ScrollBars, peer.ScrollBarsForced, peer.HideSelection, peer.ShortcutsEnabled), Is.EqualTo((false, ScrollBars.Both, true, false, false)));
    });

    box.WordWrap = true;
    box.ScrollBars = ScrollBars.Vertical;
    box.HideSelection = true;
    box.ShortcutsEnabled = true;
    Assert.That((peer.WordWrap, peer.ScrollBars, peer.HideSelection, peer.ShortcutsEnabled), Is.EqualTo((true, ScrollBars.Vertical, true, true)));
  }

  [Test]
  public void An_undefined_ScrollBars_value_is_refused() {
    var box = new TextBox();

    Assert.Throws<ArgumentOutOfRangeException>(() => box.ScrollBars = (ScrollBars)7);
  }

  [TestCase(Keys.C, KeyModifiers.Control)]
  [TestCase(Keys.V, KeyModifiers.Control)]
  [TestCase(Keys.X, KeyModifiers.Control)]
  [TestCase(Keys.A, KeyModifiers.Control)]
  [TestCase(Keys.Z, KeyModifiers.Control)]
  [TestCase(Keys.Insert, KeyModifiers.Shift)]
  [TestCase(Keys.Delete, KeyModifiers.Shift)]
  [TestCase(Keys.Back, KeyModifiers.Control)]
  public void Disabled_shortcuts_never_reach_the_editor(Keys key, KeyModifiers modifiers) {
    var box = new TextBox { ShortcutsEnabled = false };
    var backend = Realize(box);
    var seen = 0;
    box.KeyDown += (_, _) => ++seen;

    Assert.Multiple(() => {
      Assert.That(PeerOf(backend).SimulateKeyDown(key, modifiers), Is.True, "swallowed");
      Assert.That(seen, Is.Zero);
    });
  }

  [Test]
  public void Enabled_shortcuts_and_plain_keys_reach_the_editor() {
    var box = new TextBox();
    var off = new TextBox { ShortcutsEnabled = false };
    var backend = Realize(box, off);

    Assert.Multiple(() => {
      Assert.That(PeerOf(backend, 0).SimulateKeyDown(Keys.C, KeyModifiers.Control), Is.False);
      Assert.That(PeerOf(backend, 1).SimulateKeyDown(Keys.B, KeyModifiers.Control), Is.False, "not an editing shortcut");
      Assert.That(PeerOf(backend, 1).SimulateKeyDown(Keys.A), Is.False);
    });
  }

  [Test]
  public void Every_change_event_fires_once_per_change() {
    var box = new TextBox();
    var log = new List<string>();
    box.AcceptsTabChanged += (_, _) => log.Add("AcceptsTab");
    box.BorderStyleChanged += (_, _) => log.Add("BorderStyle");
    box.HideSelectionChanged += (_, _) => log.Add("HideSelection");
    box.MultilineChanged += (_, _) => log.Add("Multiline");
    box.ReadOnlyChanged += (_, _) => log.Add("ReadOnly");
    box.TextAlignChanged += (_, _) => log.Add("TextAlign");

    box.AcceptsTab = true;
    box.AcceptsTab = true;
    box.BorderStyle = BorderStyle.None;
    box.HideSelection = false;
    box.Multiline = true;
    box.ReadOnly = true;
    box.TextAlign = ContentAlignment.MiddleRight;
    box.TextAlign = ContentAlignment.TopRight; // same column

    Assert.That(log, Is.EqualTo(new[] { "AcceptsTab", "BorderStyle", "HideSelection", "Multiline", "ReadOnly", "TextAlign" }));
  }

  // --- Auto-complete ---

  private static TextBox Fruit(AutoCompleteMode mode) {
    var box = new TextBox { AutoCompleteMode = mode, AutoCompleteSource = AutoCompleteSource.CustomSource };
    box.AutoCompleteCustomSource.AddRange("apple", "apricot", "banana");
    return box;
  }

  [Test]
  public void SuggestAppend_suggests_and_appends_the_first_match() {
    var box = Fruit(AutoCompleteMode.SuggestAppend);
    var backend = Realize(box);
    var peer = PeerOf(backend);

    peer.SimulateTyping("ap");

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("apple"));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((2, 3)), "the appended rest is selected, so typing replaces it");
      Assert.That(box.SuggestionsForTest, Is.EqualTo(new[] { "apple", "apricot" }));
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Single().IsShown, Is.True);
    });
  }

  [Test]
  public void Append_keeps_the_typed_casing_and_never_appends_while_deleting() {
    var box = Fruit(AutoCompleteMode.Append);
    var backend = Realize(box);
    var peer = PeerOf(backend);

    peer.SimulateTyping("AP");
    Assert.That(box.Text, Is.EqualTo("APple"));

    peer.SimulateUserInput("AP", 2); // Backspace removes the selected completion
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("AP"));
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>(), Is.Empty, "Append alone opens no list");
    });
  }

  [Test]
  public void Suggest_lists_without_appending_and_the_keys_walk_the_list() {
    var box = Fruit(AutoCompleteMode.Suggest);
    var backend = Realize(box);
    var peer = PeerOf(backend);
    peer.SimulateTyping("a");

    Assert.That(box.Text, Is.EqualTo("a"));
    Assert.That(box.SuggestionsForTest, Is.EqualTo(new[] { "apple", "apricot" }));

    Assert.That(peer.SimulateKeyDown(Keys.Down), Is.True);
    Assert.That(peer.SimulateKeyDown(Keys.Down), Is.True);
    Assert.That(box.Text, Is.EqualTo("apricot"), "the highlighted candidate is in the box");

    Assert.That(peer.SimulateKeyDown(Keys.Enter), Is.True);
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("apricot"));
      Assert.That(box.SuggestionsForTest, Is.Empty, "Enter takes it and closes the list");
      Assert.That(box.SelectionStart, Is.EqualTo(7));
    });
  }

  [Test]
  public void Escape_closes_the_list_and_gives_back_what_was_typed() {
    var box = Fruit(AutoCompleteMode.Suggest);
    var backend = Realize(box);
    var peer = PeerOf(backend);
    peer.SimulateTyping("ap");
    peer.SimulateKeyDown(Keys.Down);

    Assert.That(peer.SimulateKeyDown(Keys.Escape), Is.True);
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("ap"));
      Assert.That(box.SuggestionsForTest, Is.Empty);
    });
  }

  [Test]
  public void A_click_on_a_suggestion_takes_it() {
    var box = Fruit(AutoCompleteMode.Suggest);
    var backend = Realize(box);
    PeerOf(backend).SimulateTyping("a");
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();

    popup.RaiseMouseDown(10, 1);

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("apple"), "the first row");
      Assert.That(box.Modified, Is.True);
      Assert.That(popup.IsShown, Is.False);
    });
  }

  [Test]
  public void Nothing_completes_without_a_source_or_on_a_multiline_box() {
    var none = new TextBox { AutoCompleteMode = AutoCompleteMode.SuggestAppend };
    none.AutoCompleteCustomSource.Add("apple");
    var multiline = Fruit(AutoCompleteMode.SuggestAppend);
    multiline.Multiline = true;
    var backend = Realize(none, multiline);

    PeerOf(backend, 0).SimulateTyping("ap");
    PeerOf(backend, 1).SimulateTyping("ap");

    Assert.Multiple(() => {
      Assert.That(none.Text, Is.EqualTo("ap"));
      Assert.That(multiline.Text, Is.EqualTo("ap"));
    });
  }

  [Test]
  public void The_file_system_source_completes_paths_in_the_typed_folder() {
    var folder = Path.Combine(Path.GetTempPath(), "nf-autocomplete-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(folder, "alpha"));
    File.WriteAllText(Path.Combine(folder, "alpine.txt"), "");
    try {
      var files = new TextBox { AutoCompleteMode = AutoCompleteMode.Suggest, AutoCompleteSource = AutoCompleteSource.FileSystem };
      var folders = new TextBox { AutoCompleteMode = AutoCompleteMode.Suggest, AutoCompleteSource = AutoCompleteSource.FileSystemDirectories };
      var backend = Realize(files, folders);
      var typed = Path.Combine(folder, "al");

      PeerOf(backend, 0).SimulateUserInput(typed);
      var fileMatches = files.SuggestionsForTest.ToArray();
      PeerOf(backend, 1).SimulateUserInput(typed);

      Assert.Multiple(() => {
        Assert.That(fileMatches, Is.EqualTo(new[] { Path.Combine(folder, "alpha"), Path.Combine(folder, "alpine.txt") }));
        Assert.That(folders.SuggestionsForTest, Is.EqualTo(new[] { Path.Combine(folder, "alpha") }));
      });
    } finally {
      Directory.Delete(folder, recursive: true);
    }
  }

  [Test]
  public void A_box_that_never_completes_allocates_no_completion_part() {
    var box = new TextBox();

    Assert.Multiple(() => {
      Assert.That(box.AutoCompleteMode, Is.EqualTo(AutoCompleteMode.None));
      Assert.That(box.AutoCompleteSource, Is.EqualTo(AutoCompleteSource.None));
      Assert.That(box.SuggestionsForTest, Is.Empty);
    });
  }
}
