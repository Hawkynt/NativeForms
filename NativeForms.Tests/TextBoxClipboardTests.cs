using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #562: the WinForms <c>TextBoxBase</c> clipboard and undo methods — <c>Copy</c>, <c>Cut</c>, <c>Paste</c>,
/// <c>Paste(string)</c>, <c>Undo</c>, <c>CanUndo</c>, <c>ClearUndo</c>, <c>ScrollToCaret</c>, <c>DeselectAll</c> —
/// against the test backend's clipboard, through the core's own undo buffer (a widget without one, as on GTK 3)
/// and through the widget's (as on Win32).
/// </summary>
[TestFixture]
internal sealed class TextBoxClipboardTests {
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
  public void Copy_puts_the_selection_on_the_clipboard_and_leaves_the_text() {
    var box = new TextBox { Text = "hello world" };
    var backend = Realize(box);
    box.Select(6, 5);

    box.Copy();

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts, Is.EqualTo(new[] { "world" }));
      Assert.That(box.Text, Is.EqualTo("hello world"));
      Assert.That(box.Modified, Is.False);
    });
  }

  [Test]
  public void Copy_and_Cut_do_nothing_without_a_selection_or_in_a_password_box() {
    var plain = new TextBox { Text = "abc" };
    var secret = new TextBox { Text = "abc", PasswordChar = '*' };
    var backend = Realize(plain, secret);
    secret.SelectAll();

    plain.Copy();
    plain.Cut();
    secret.Copy();
    secret.Cut();

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts, Is.Empty);
      Assert.That(plain.Text, Is.EqualTo("abc"));
      Assert.That(secret.Text, Is.EqualTo("abc"));
    });
  }

  [Test]
  public void Cut_moves_the_selection_to_the_clipboard_as_a_user_edit() {
    var box = new TextBox { Text = "abcdef" };
    var backend = Realize(box);
    box.Select(1, 3);
    var changed = 0;
    var modified = 0;
    box.TextChanged += (_, _) => changed++;
    box.ModifiedChanged += (_, _) => modified++;

    box.Cut();

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts, Is.EqualTo(new[] { "bcd" }));
      Assert.That(box.Text, Is.EqualTo("aef"));
      Assert.That(PeerOf(backend).Text, Is.EqualTo("aef"));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((1, 0)));
      Assert.That(box.Modified, Is.True);
      Assert.That((changed, modified), Is.EqualTo((1, 1)));
    });
  }

  [Test]
  public void Cut_in_a_read_only_box_only_copies() {
    var box = new TextBox { Text = "abcdef", ReadOnly = true };
    var backend = Realize(box);
    box.Select(0, 2);

    box.Cut();

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts, Is.EqualTo(new[] { "ab" }));
      Assert.That(box.Text, Is.EqualTo("abcdef"));
    });
  }

  [Test]
  public void Paste_replaces_the_selection_with_the_clipboard_text_and_parks_the_caret_after_it() {
    var box = new TextBox { Text = "hello world" };
    var backend = Realize(box);
    backend.ClipboardText = "there";
    box.Select(6, 5);
    var changed = 0;
    box.TextChanged += (_, _) => changed++;

    box.Paste();

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("hello there"));
      Assert.That(PeerOf(backend).Text, Is.EqualTo("hello there"));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((11, 0)));
      Assert.That(box.Modified, Is.True);
      Assert.That(changed, Is.EqualTo(1));
    });
  }

  [Test]
  public void Paste_does_nothing_in_a_read_only_box_or_with_an_empty_clipboard() {
    var locked = new TextBox { Text = "a", ReadOnly = true };
    var empty = new TextBox { Text = "b" };
    var backend = Realize(locked, empty);

    backend.ClipboardText = "x";
    locked.Paste();
    backend.ClipboardText = null;
    empty.Paste();

    Assert.Multiple(() => {
      Assert.That(locked.Text, Is.EqualTo("a"));
      Assert.That(empty.Text, Is.EqualTo("b"));
      Assert.That(empty.CanUndo, Is.False);
    });
  }

  [Test]
  public void Paste_honours_MaxLength_CharacterCasing_and_the_single_line() {
    var limited = new TextBox { Text = "abc", MaxLength = 5 };
    var upper = new TextBox { CharacterCasing = CharacterCasing.Upper };
    var single = new TextBox();
    var multi = new TextBox { Multiline = true };
    var backend = Realize(limited, upper, single, multi);
    limited.Select(3, 0);

    limited.Paste("defgh");
    upper.Paste("shout");
    single.Paste("first\r\nsecond");
    multi.Paste("first\nsecond");

    Assert.Multiple(() => {
      Assert.That(limited.Text, Is.EqualTo("abcde"), "cut to the room MaxLength leaves");
      Assert.That(upper.Text, Is.EqualTo("SHOUT"));
      Assert.That(single.Text, Is.EqualTo("first"), "a single-line box takes the first line");
      Assert.That(multi.Text, Is.EqualTo("first\nsecond"));
    });
  }

  [Test]
  public void Paste_of_a_string_is_the_programs_own_write_and_works_in_a_read_only_box() {
    var box = new TextBox { Text = "ab", ReadOnly = true };
    Realize(box);
    box.Select(1, 0);

    box.Paste("X");

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("aXb"));
      Assert.That(box.SelectionStart, Is.EqualTo(2));
      Assert.That(box.CanUndo, Is.True);
    });
  }

  [Test]
  public void Undo_takes_a_paste_back_and_a_second_undo_redoes_it() {
    var box = new TextBox { Text = "hello world" };
    var backend = Realize(box);
    box.Select(6, 5);
    box.Paste("there");
    var changed = 0;
    box.TextChanged += (_, _) => changed++;

    Assert.That(box.CanUndo, Is.True);
    box.Undo();
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("hello world"));
      Assert.That(PeerOf(backend).Text, Is.EqualTo("hello world"));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((6, 5)), "the replaced selection comes back");
      Assert.That(box.CanUndo, Is.True);
    });

    box.Undo();
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("hello there"));
      Assert.That(changed, Is.EqualTo(2));
      Assert.That(box.Modified, Is.True);
    });
  }

  [Test]
  public void ClearUndo_and_assigning_the_text_forget_the_edit() {
    var box = new TextBox();
    Realize(box);
    box.Paste("one");
    Assert.That(box.CanUndo, Is.True);

    box.ClearUndo();
    Assert.That(box.CanUndo, Is.False);
    box.Undo();
    Assert.That(box.Text, Is.EqualTo("one"));

    box.Paste("two");
    box.Text = "assigned";
    Assert.That(box.CanUndo, Is.False);
  }

  [Test]
  public void A_run_of_typing_goes_back_in_one_undo() {
    var box = new TextBox();
    var backend = Realize(box);
    var peer = PeerOf(backend);

    peer.SimulateTyping("word");
    Assert.That(box.CanUndo, Is.True);
    box.Undo();

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.Empty);
      Assert.That(peer.Text, Is.Empty);
    });
  }

  [Test]
  public void Typing_somewhere_else_starts_an_edit_of_its_own() {
    var box = new TextBox();
    var backend = Realize(box);
    var peer = PeerOf(backend);
    peer.SimulateTyping("abc");
    peer.SetSelection(0, 0);

    peer.SimulateTyping("X");
    box.Undo();

    Assert.That(box.Text, Is.EqualTo("abc"));
  }

  [Test]
  public void Ctrl_Z_undoes_through_the_core_while_the_widget_keeps_no_undo_buffer() {
    var box = new TextBox();
    var shortcutless = new TextBox { ShortcutsEnabled = false };
    var backend = Realize(box, shortcutless);
    box.Paste("abc");
    shortcutless.Paste("abc");

    Assert.Multiple(() => {
      Assert.That(PeerOf(backend).SimulateKeyDown(Keys.Z, KeyModifiers.Control), Is.True);
      Assert.That(box.Text, Is.Empty);
      Assert.That(PeerOf(backend, 1).SimulateKeyDown(Keys.Z, KeyModifiers.Control), Is.True, "swallowed, as every disabled shortcut");
      Assert.That(shortcutless.Text, Is.EqualTo("abc"));
    });
  }

  [Test]
  public void A_widget_with_an_undo_buffer_makes_the_edits_and_keeps_the_undo() {
    var box = new TextBox { Text = "hello world" };
    var backend = Realize(box);
    var peer = PeerOf(backend);
    peer.NativeEditing = true;
    backend.ClipboardText = "there";
    box.Select(6, 5);
    var changed = 0;
    box.TextChanged += (_, _) => changed++;

    box.Paste();
    Assert.Multiple(() => {
      Assert.That(peer.Calls, Does.Contain("replaceSelection=there"));
      Assert.That(box.Text, Is.EqualTo("hello there"));
      Assert.That(box.Modified, Is.True);
      Assert.That(changed, Is.EqualTo(1));
      Assert.That(box.CanUndo, Is.True);
      Assert.That(peer.SimulateKeyDown(Keys.Z, KeyModifiers.Control), Is.False, "the widget answers its own Ctrl+Z");
    });

    box.Undo();
    Assert.Multiple(() => {
      Assert.That(peer.Calls, Does.Contain("undo"));
      Assert.That(box.Text, Is.EqualTo("hello world"));
    });

    box.ClearUndo();
    Assert.Multiple(() => {
      Assert.That(peer.Calls, Does.Contain("clearUndo"));
      Assert.That(box.CanUndo, Is.False);
    });
  }

  [Test]
  public void A_widget_with_an_undo_buffer_still_gets_the_cased_and_limited_text() {
    var box = new TextBox { CharacterCasing = CharacterCasing.Lower, MaxLength = 3 };
    var backend = Realize(box);
    var peer = PeerOf(backend);
    peer.NativeEditing = true;

    box.Paste("ABCDE");

    Assert.Multiple(() => {
      Assert.That(peer.Calls, Does.Contain("replaceSelection=abc"));
      Assert.That(box.Text, Is.EqualTo("abc"));
    });
  }

  [Test]
  public void ScrollToCaret_reaches_the_widget_and_DeselectAll_collapses_the_selection() {
    var box = new TextBox { Multiline = true, Text = "one\ntwo" };
    var backend = Realize(box);
    box.Select(2, 3);

    box.ScrollToCaret();
    box.DeselectAll();

    Assert.Multiple(() => {
      Assert.That(PeerOf(backend).Calls, Does.Contain("scrollToCaret"));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((2, 0)));
      Assert.That(box.Text, Is.EqualTo("one\ntwo"));
    });
  }

  [Test]
  public void An_unrealized_box_pastes_and_undoes_too() {
    var box = new TextBox { Text = "ab" };
    box.Select(2, 0);

    box.Paste("cd");
    Assert.That(box.Text, Is.EqualTo("abcd"));
    box.Undo();

    Assert.That(box.Text, Is.EqualTo("ab"));
  }

  [Test]
  public void A_masked_box_copies_in_its_format_pastes_through_the_mask_and_keeps_no_undo() {
    var box = new MaskedTextBox { Mask = "000-000", CutCopyMaskFormat = MaskFormat.ExcludePromptAndLiterals };
    var backend = Realize(box);
    box.Select(0, 0);

    box.Paste("12a3456");
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("123-456"), "the letter no slot takes is skipped by the lenient paste");
      Assert.That(box.CanUndo, Is.False);
    });

    box.SelectAll();
    box.Copy();
    Assert.That(backend.ClipboardTexts[^1], Is.EqualTo("123456"));

    box.Undo();
    Assert.That(box.Text, Is.EqualTo("123-456"));
  }

  [Test]
  public void A_masked_box_cuts_its_selection_and_pulls_the_rest_back() {
    var box = new MaskedTextBox { Mask = "000-000", Text = "123456" };
    var backend = Realize(box);
    box.Select(0, 2);

    box.Cut();

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts[^1], Is.EqualTo("12"));
      Assert.That(box.Text, Is.EqualTo("345-6"));
    });
  }

  [Test]
  public void A_rich_text_box_pastes_and_undoes_like_a_text_box() {
    var box = new RichTextBox { Text = "rich" };
    var backend = Realize(box);
    backend.ClipboardText = "er";
    box.Select(4, 0);

    box.Paste();
    Assert.That(box.Text, Is.EqualTo("richer"));
    box.Undo();

    Assert.That(box.Text, Is.EqualTo("rich"));
  }

  [Test]
  public void The_code_editor_pastes_a_string_and_deselects() {
    var box = new CodeTextBox { Text = "ab", ReadOnly = true };
    box.Select(1, 1);

    box.DeselectAll();
    Assert.That(box.SelectionLength, Is.Zero);
    box.Paste("X\r\nY");

    Assert.That(box.Text, Is.EqualTo("aX\nYb"));
  }
}
