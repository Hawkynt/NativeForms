using System.Drawing;

namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// The "can I click it and type into it" sweep: every text-entry surface in the gallery is clicked
/// with a synthesized press, typed into with synthesized key strokes, and then asked whether the
/// characters actually arrived.
/// </summary>
/// <remarks>
/// Focus and text entry are the two things a user notices within seconds and the two things the rest
/// of the walkthrough establishes only indirectly — a check that assigns <c>Text</c> from code or
/// calls <see cref="Control.Focus"/> proves the property works, not that the widget is reachable with
/// a mouse. The surfaces here differ enough underneath to be worth exercising one by one: a native
/// <c>GtkEntry</c>, a native <c>GtkTextView</c>, an owner-drawn field running the toolkit's own
/// caret, and the hosted editors a spinner or an editable combo box puts inside itself.
/// <para>
/// For a composite the focus lands on the hosted child, not on the shell — <see cref="Control.Focused"/>
/// is a per-control answer here exactly as in Windows Forms — so those are asked whether they hold
/// the focus anywhere inside themselves.
/// </para>
/// </remarks>
internal sealed partial class Autopilot {
  /// <summary>How far into a hosted editor a click aims. Far enough in to clear the shell's own
  /// frame: a press within a few pixels of the editor's left edge is absorbed before it reaches
  /// the editor and leaves the focus where it was.</summary>
  private const int _EditorInset = 60;

  /// <summary>Clicks into every text surface, types, and checks the characters landed.</summary>
  private void DriveTextEntry() {
    Section("Text entry");

    // Every check here asks where the keyboard focus went, and the modal dialog the previous
    // section opened may have taken the window's activation away with it.
    this.ActivateGallery();
    this.SelectTab(1);

    var single = _form.Part<TextBox>("input.single");
    this.CheckTyping("TextBox: a click focuses the single-line field and typing lands in it", single, "NF", control => {
      this.Click(control, control.Width - 12, control.Height / 2);
      this.Key(KeySym.End);
    });

    var password = _form.Part<TextBox>("input.password");
    this.CheckTyping("TextBox: a click focuses the password field and typing lands in it", password, "99", control => {
      this.Click(control, control.Width - 12, control.Height / 2);
      this.Key(KeySym.End);
    });

    var multiline = _form.Part<TextBox>("input.multiline");
    this.CheckTyping("TextBox: a click focuses the multiline field and typing lands in it", multiline, "tail", control => {
      this.Click(control, 40, 12);
      this.Key(KeySym.End);
    });

    var rich = _form.Part<RichTextBox>("input.rich");
    this.CheckTyping("RichTextBox: a click focuses it and typing lands in it", rich, "edit", control => {
      this.Click(control, 40, 12);
      this.Key(KeySym.End);
    });

    var search = _form.Part<SearchBox>("input.search");
    this.CheckTyping("SearchBox: a click focuses it and typing lands in it", search, "grid", control =>
        this.Click(control, 40, control.Height / 2));

    // The masked field rewrites whatever it is given, so it is checked on the digits that survive
    // the mask rather than on the literal key strokes.
    var masked = _form.Part<MaskedTextBox>("input.masked");
    this.Check("MaskedTextBox: a click focuses it and typed digits land in the mask", () => {
      this.Click(masked, 40, this.Read(() => masked.Height) / 2);
      this.ExpectTrue("the masked text box did not take the focus from a click", this.HoldsFocus(masked));
      this.Key(KeySym.Home);
      this.Type("5551234567");
      var text = this.Read(() => masked.Text);
      var digits = Digits(text);
      this.ExpectTrue(
          $"the mask holds \"{text}\" ({digits}) after typing 5551234567",
          digits.Contains("5551234567", StringComparison.Ordinal));
    });

    var domain = _form.Part<DomainUpDown>("input.domain");
    this.Check("DomainUpDown: a click reaches its hosted editor and typing changes its text", () => {
      this.Click(domain, _EditorInset, this.Read(() => domain.Height) / 2);
      this.ExpectTrue("the domain spinner did not take the focus from a click on its editor", this.HoldsFocus(domain));
      this.ClearEditor();
      this.Type("Friday");
      var text = this.Read(() => domain.Text);
      this.ExpectTrue($"DomainUpDown.Text is \"{text}\" after typing Friday", text.Contains("Friday", StringComparison.Ordinal));
    });

    var numeric = _form.Part<NumericUpDown>("input.numeric");
    this.Check("NumericUpDown: a click reaches its hosted editor and typing changes the value", () => {
      var before = this.Read(() => numeric.Value);
      this.Click(numeric, _EditorInset, this.Read(() => numeric.Height) / 2);
      this.ExpectTrue("the spinner did not take the focus from a click on its editor", this.HoldsFocus(numeric));
      this.ClearEditor();
      this.Type("13");
      this.ExpectTrue(
          $"NumericUpDown.Text is \"{this.Read(() => numeric.Text)}\" after typing 13",
          this.Read(() => numeric.Text).Contains("13", StringComparison.Ordinal));

      // The edit commits when the focus leaves. Enter is not a commit point yet — docs/PRD.md
      // §7.3 tracks the ITextBoxPeer.KeyDown wiring that would make it one — so the check drives
      // the commit the way the control currently defines it.
      this.FocusOn(single);
      var after = this.Read(() => numeric.Value);
      this.ExpectChanged("NumericUpDown.Value after typing 13", before, after);
      this.Expect("NumericUpDown.Value after typing 13", after, 13m);
    });

    this.SelectTab(2);
    var comboEdit = _form.Part<ComboBox>("lists.comboEdit");
    this.Check("ComboBox: a click on an editable field's text area focuses it and typing lands in it", () => {
      // Deliberately left of the arrow zone: a click on the arrow opens the list instead.
      this.Click(comboEdit, _EditorInset, this.Read(() => comboEdit.Height) / 2);
      this.ExpectTrue("the editable combo box did not take the focus from a click", this.HoldsFocus(comboEdit));
      this.ClearEditor();
      this.Type("gamma");
      var text = this.Read(() => comboEdit.Text);
      this.ExpectTrue($"ComboBox.Text is \"{text}\" after typing gamma", text.Contains("gamma", StringComparison.Ordinal));
      this.Key(KeySym.Escape);
    });
  }

  /// <summary>
  /// F1 on a field with a help string — a native text box, then a native button, which keeps its keys
  /// to itself and is only reached through the window's own key hook — puts the help popup up, and
  /// Escape takes it down again.
  /// </summary>
  private void DriveHelp() {
    var help = _form.Part<HelpProvider>("chrome.help");
    var single = _form.Part<TextBox>("input.single");
    this.SelectTab(1);
    this.Check("HelpProvider: F1 in a text box shows its help string in a popup, and Escape closes it", () => {
      this.ExpectTrue("the single-line field carries no help string", this.Read(() => help.GetHelpString(single)?.Length) > 0);
      this.Click(single, this.Read(() => single.Width) - 12, this.Read(() => single.Height) / 2);
      this.ExpectHelpPopup("TextBox");
    });

    var click = _form.Part<Button>("basics.click");
    this.SelectTab(0);
    this.Check("HelpProvider: F1 on a native button reaches its help through the window", () => {
      this.ExpectTrue("the button carries no help string", this.Read(() => help.GetHelpString(click)?.Length) > 0);
      this.FocusOn(click);
      this.ExpectTrue("the button did not take the focus", this.HoldsFocus(click));
      this.ExpectHelpPopup("Button");
    });
  }

  /// <summary>Presses F1, expects a popup toplevel, then closes it with Escape.</summary>
  private void ExpectHelpPopup(string what) {
    this.Key(KeySym.F1);
    var popup = this.WaitForPopup();
    this.ExpectTrue($"no help popup appeared after F1 on the {what}", popup != 0);
    if (popup == 0)
      return;

    this.KeyInto(popup, KeySym.Escape);
    var deadline = Environment.TickCount64 + 1500;
    while (this.Popups().Count > 0 && Environment.TickCount64 < deadline)
      this.Settle(40);

    this.ExpectTrue($"the help popup over the {what} stayed up after Escape", this.Popups().Count == 0);
  }

  /// <summary>
  /// Clicks into <paramref name="control"/> the way <paramref name="reach"/> says to, types
  /// <paramref name="typed"/>, and checks both that the click moved the focus and that the
  /// characters ended up in the control's own <see cref="Control.Text"/>.
  /// </summary>
  private void CheckTyping<T>(string name, T control, string typed, Action<T> reach)
      where T : Control
      => this.Check(name, () => {
        var before = this.Read(() => control.Text);
        reach(control);
        this.ExpectTrue($"{typeof(T).Name} did not take the focus from a click", this.HoldsFocus(control));
        this.Type(typed);
        var after = this.Read(() => control.Text);
        this.ExpectChanged($"{typeof(T).Name}.Text after typing \"{typed}\"", before, after);
        this.ExpectTrue(
              $"{typeof(T).Name}.Text is \"{Shorten(after)}\" after typing \"{typed}\" into it",
              after.Contains(typed, StringComparison.Ordinal));
      });

  /// <summary>Empties the focused editor with the End key and a run of backspaces — the select-all
  /// accelerator is a text-widget binding the synthesized key path does not reach.</summary>
  private void ClearEditor() {
    this.Key(KeySym.End);
    for (var i = 0; i < 24; ++i)
      this.Key(KeySym.BackSpace);
  }

  /// <summary>Whether <paramref name="control"/> holds the keyboard focus itself or through one of
  /// its descendants — the composite's version of <see cref="Control.Focused"/>.</summary>
  private bool HoldsFocus(Control control) => this.Read(() => FocusedWithin(control));

  /// <summary>Whether a control or anything nested inside it is focused.</summary>
  private static bool FocusedWithin(Control control) {
    if (control.Focused)
      return true;

    var children = control.Controls;
    for (var i = 0; i < children.Count; ++i)
      if (FocusedWithin(children[i]))
        return true;

    return false;
  }

  /// <summary>The digits of a string, which is what survives a mask's literals.</summary>
  private static string Digits(string text) {
    var buffer = new char[text.Length];
    var length = 0;
    foreach (var c in text)
      if (char.IsAsciiDigit(c))
        buffer[length++] = c;

    return new(buffer, 0, length);
  }
}
