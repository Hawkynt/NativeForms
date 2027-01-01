using System.Globalization;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #444: the MaskedTextProvider options of <see cref="MaskedTextBox"/> — output formats, insert and overwrite,
/// prompt and space handling, literals, ASCII, culture separators, the prompt on leave, type validation and
/// the change events.
/// </summary>
[TestFixture]
internal sealed class MaskedTextBoxOptionsTests {
  private static (HeadlessBackend Backend, HeadlessTextBoxPeer Peer, TextBox Other) Realize(MaskedTextBox box) {
    var backend = new HeadlessBackend();
    var form = new Form();
    var other = new TextBox();
    form.Controls.Add(box);
    form.Controls.Add(other);
    Application.Run(form, backend);
    return (backend, backend.Created.OfType<HeadlessTextBoxPeer>().First(), other);
  }

  [Test]
  public void Text_reads_with_the_literals_and_without_trailing_empty_slots_by_default() {
    var box = new MaskedTextBox { Culture = CultureInfo.InvariantCulture, Mask = "00/00/0000" };

    Assert.Multiple(() => {
      Assert.That(box.TextMaskFormat, Is.EqualTo(MaskFormat.IncludeLiterals));
      Assert.That(box.Text, Is.EqualTo("  /  /"));
    });

    box.Text = "1203";
    Assert.That(box.Text, Is.EqualTo("12/03/"));
  }

  [TestCase(MaskFormat.ExcludePromptAndLiterals, "13")]
  [TestCase(MaskFormat.IncludePrompt, "1_3_")]
  [TestCase(MaskFormat.IncludeLiterals, "1 -3")]
  [TestCase(MaskFormat.IncludePromptAndLiterals, "1_-3_")]
  public void TextMaskFormat_chooses_what_Text_reads(MaskFormat format, string expected) {
    var box = new MaskedTextBox { Mask = "00-00", TextMaskFormat = format };
    box.Text = "1_3";

    Assert.That(box.Text, Is.EqualTo(expected));
  }

  [Test]
  public void Typing_in_insert_mode_moves_the_characters_after_the_caret() {
    var box = new MaskedTextBox { Mask = "00-00", TextMaskFormat = MaskFormat.IncludePromptAndLiterals };
    var (_, peer, _) = Realize(box);
    peer.SimulateTyping("123");

    peer.SetSelection(0, 0);
    peer.SimulateTyping("9");

    Assert.Multiple(() => {
      Assert.That(box.IsOverwriteMode, Is.False);
      Assert.That(box.Text, Is.EqualTo("91-23"));
    });
  }

  [Test]
  public void Inserting_into_a_full_mask_is_refused() {
    var box = new MaskedTextBox { Mask = "00-00", TextMaskFormat = MaskFormat.IncludePromptAndLiterals };
    var (_, peer, _) = Realize(box);
    peer.SimulateTyping("1234");
    MaskInputRejectedEventArgs? rejected = null;
    box.MaskInputRejected += (_, e) => rejected = e;

    peer.SetSelection(0, 0);
    peer.SimulateTyping("9");

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("12-34"));
      Assert.That(rejected?.RejectionHint, Is.EqualTo(MaskedTextResultHint.UnavailableEditPosition));
    });
  }

  [Test]
  public void Delete_pulls_the_characters_after_it_back() {
    var box = new MaskedTextBox { Mask = "00-00", TextMaskFormat = MaskFormat.IncludePromptAndLiterals };
    var (_, peer, _) = Realize(box);
    peer.SimulateTyping("1234");

    peer.SimulateUserInput("2-34", 0); // Delete at the start

    Assert.That(box.Text, Is.EqualTo("23-4_"));
  }

  [Test]
  public void The_Insert_key_toggles_overwrite_mode_under_the_default_InsertKeyMode() {
    var box = new MaskedTextBox { Mask = "00-00", TextMaskFormat = MaskFormat.IncludePromptAndLiterals };
    var (_, peer, _) = Realize(box);
    var raised = 0;
    box.IsOverwriteModeChanged += (_, _) => ++raised;
    peer.SimulateTyping("1234");

    Assert.That(peer.SimulateKeyDown(Keys.Insert), Is.True);
    peer.SetSelection(0, 0);
    peer.SimulateTyping("9");

    Assert.Multiple(() => {
      Assert.That(box.IsOverwriteMode, Is.True);
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(box.Text, Is.EqualTo("92-34"));
    });

    box.InsertKeyMode = InsertKeyMode.Insert;
    Assert.Multiple(() => {
      Assert.That(box.IsOverwriteMode, Is.False);
      Assert.That(raised, Is.EqualTo(2));
      Assert.That(peer.SimulateKeyDown(Keys.Insert), Is.False, "a fixed mode leaves the key alone");
    });
  }

  [Test]
  public void A_typed_space_empties_its_slot_unless_ResetOnSpace_is_off() {
    var box = new MaskedTextBox { Mask = "99", TextMaskFormat = MaskFormat.IncludePromptAndLiterals, InsertKeyMode = InsertKeyMode.Overwrite };
    var (_, peer, _) = Realize(box);
    peer.SimulateTyping("12");
    peer.SetSelection(0, 0);
    peer.SimulateTyping(" ");
    Assert.That(box.Text, Is.EqualTo("_2"));

    box.ResetOnSpace = false;
    peer.SetSelection(1, 0);
    peer.SimulateTyping(" ");
    Assert.That(box.Text, Is.EqualTo("_ "), "an optional digit takes a space as input");
  }

  [Test]
  public void The_prompt_is_refused_as_input_when_AllowPromptAsInput_is_off() {
    var box = new MaskedTextBox { Mask = "00", AllowPromptAsInput = false };
    var (_, peer, _) = Realize(box);
    MaskInputRejectedEventArgs? rejected = null;
    box.MaskInputRejected += (_, e) => rejected = e;

    peer.SimulateTyping("_");

    Assert.That(rejected?.RejectionHint, Is.EqualTo(MaskedTextResultHint.PromptCharNotAllowed));
  }

  [Test]
  public void ResetOnPrompt_off_treats_the_prompt_as_input() {
    var box = new MaskedTextBox { Mask = "00", ResetOnPrompt = false };
    var (_, peer, _) = Realize(box);
    MaskInputRejectedEventArgs? rejected = null;
    box.MaskInputRejected += (_, e) => rejected = e;

    peer.SimulateTyping("_");

    Assert.That(rejected?.RejectionHint, Is.EqualTo(MaskedTextResultHint.InvalidInput), "a digit slot does not take it");
  }

  [Test]
  public void SkipLiterals_off_makes_a_typed_literal_input_for_the_next_slot() {
    var box = new MaskedTextBox { Mask = "0-0", SkipLiterals = false };
    var (_, peer, _) = Realize(box);
    peer.SimulateTyping("1");
    MaskInputRejectedEventArgs? rejected = null;
    box.MaskInputRejected += (_, e) => rejected = e;

    peer.SimulateTyping("-");

    Assert.That(rejected, Is.Not.Null);
  }

  [Test]
  public void AsciiOnly_refuses_letters_outside_ASCII() {
    var box = new MaskedTextBox { Mask = "LL", AsciiOnly = true, TextMaskFormat = MaskFormat.IncludePromptAndLiterals };
    var (_, peer, _) = Realize(box);
    MaskInputRejectedEventArgs? rejected = null;
    box.MaskInputRejected += (_, e) => rejected = e;

    peer.SimulateTyping("aä");

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("a_"));
      Assert.That(rejected?.RejectionHint, Is.EqualTo(MaskedTextResultHint.AsciiCharacterExpected));
    });
  }

  [Test]
  public void A_paste_applies_what_fits_unless_RejectInputOnFirstFailure() {
    var lenient = new MaskedTextBox { Mask = "0000", TextMaskFormat = MaskFormat.IncludePromptAndLiterals };
    var (_, peer, _) = Realize(lenient);
    var rejections = 0;
    lenient.MaskInputRejected += (_, _) => ++rejections;
    peer.SimulateUserInput("1x2", 0);
    Assert.Multiple(() => {
      Assert.That(lenient.Text, Is.EqualTo("12__"));
      Assert.That(rejections, Is.EqualTo(1));
    });

    var strict = new MaskedTextBox { Mask = "0000", TextMaskFormat = MaskFormat.IncludePromptAndLiterals, RejectInputOnFirstFailure = true };
    var (_, strictPeer, _) = Realize(strict);
    strictPeer.SimulateUserInput("1x2", 0);
    Assert.That(strict.Text, Is.EqualTo("____"));
  }

  [Test]
  public void BeepOnError_sounds_the_alert_for_a_rejected_key() {
    var box = new MaskedTextBox { Mask = "00", BeepOnError = true };
    var (backend, peer, _) = Realize(box);

    peer.SimulateTyping("x");

    Assert.That(backend.BeepCount, Is.EqualTo(1));
  }

  [Test]
  public void The_culture_placeholders_take_the_culture_separators() {
    // Built by hand, so the test does not depend on the culture data the runtime ships (or does not, under
    // invariant globalization).
    var german = (CultureInfo)CultureInfo.InvariantCulture.Clone();
    german.DateTimeFormat.DateSeparator = ".";
    var box = new MaskedTextBox { Culture = german, Mask = "00/00/0000 00:00", TextMaskFormat = MaskFormat.IncludePromptAndLiterals };
    box.Text = "010220241230";
    Assert.That(box.Text, Is.EqualTo("01.02.2024 12:30"));

    box.Culture = CultureInfo.InvariantCulture;
    Assert.That(box.Text, Is.EqualTo("01/02/2024 12:30"), "what was entered survives the new separators");
  }

  [Test]
  public void The_case_markers_case_what_is_typed() {
    var box = new MaskedTextBox { Mask = ">LL<LL|LL", TextMaskFormat = MaskFormat.IncludePromptAndLiterals };

    box.Text = "abCDeF";

    Assert.That(box.Text, Is.EqualTo("ABcdeF"));
  }

  [Test]
  public void HidePromptOnLeave_shows_spaces_in_the_widget_while_unfocused() {
    var box = new MaskedTextBox { Mask = "00-00", HidePromptOnLeave = true, TextMaskFormat = MaskFormat.IncludePromptAndLiterals };
    var (_, peer, other) = Realize(box);
    box.Focus();
    peer.SimulateTyping("1");

    other.Focus();
    Assert.Multiple(() => {
      Assert.That(peer.Text, Is.EqualTo("1 -  "));
      Assert.That(box.Text, Is.EqualTo("1_-__"), "the content keeps its prompts");
    });

    box.Focus();
    Assert.That(peer.Text, Is.EqualTo("1_-__"));
  }

  [Test]
  public void Copy_puts_the_selection_on_the_clipboard_in_CutCopyMaskFormat() {
    var box = new MaskedTextBox { Mask = "(000) 000", CutCopyMaskFormat = MaskFormat.ExcludePromptAndLiterals };
    var (backend, peer, _) = Realize(box);
    box.Text = "12345";
    box.SelectAll();

    Assert.Multiple(() => {
      Assert.That(peer.SimulateKeyDown(Keys.C, KeyModifiers.Control), Is.True);
      Assert.That(backend.ClipboardTexts[^1], Is.EqualTo("12345"));
    });

    box.CutCopyMaskFormat = MaskFormat.IncludePromptAndLiterals;
    Assert.That(peer.SimulateKeyDown(Keys.X, KeyModifiers.Control), Is.True);
    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts[^1], Is.EqualTo("(123) 45_"));
      Assert.That(box.GetTextWithoutPromptOrLiterals(), Is.Empty, "a cut removes the selection");
    });
  }

  [Test]
  public void Type_validation_reports_success_when_the_focus_leaves() {
    var box = new MaskedTextBox { Culture = CultureInfo.InvariantCulture, Mask = "00/00/0000", ValidatingType = typeof(DateTime) };
    var (_, peer, other) = Realize(box);
    TypeValidationEventArgs? result = null;
    box.TypeValidationCompleted += (_, e) => result = e;
    box.Focus();
    peer.SimulateTyping("12252024");

    other.Focus();

    Assert.Multiple(() => {
      Assert.That(result, Is.Not.Null);
      Assert.That(result!.IsValidInput, Is.True);
      Assert.That(result.ValidatingType, Is.EqualTo(typeof(DateTime)));
      Assert.That(result.ReturnValue, Is.EqualTo(new DateTime(2024, 12, 25)));
    });
  }

  [Test]
  public void Type_validation_reports_a_failure_with_a_message() {
    var box = new MaskedTextBox { Mask = "000", ValidatingType = typeof(byte) };
    box.Text = "999";
    TypeValidationEventArgs? result = null;
    box.TypeValidationCompleted += (_, e) => result = e;

    Assert.Multiple(() => {
      Assert.That(box.ValidateText(), Is.Null);
      Assert.That(result!.IsValidInput, Is.False);
      Assert.That(result.Message, Does.Contain("999"));
    });
  }

#if NET8_0_OR_GREATER // IParsable
  [Test]
  public void Any_parsable_type_validates_through_SetValidatingType() {
    var box = new MaskedTextBox { Mask = "0000" };
    box.SetValidatingType<Half>();
    box.Text = "1234";

    Assert.Multiple(() => {
      Assert.That(box.ValidatingType, Is.EqualTo(typeof(Half)));
      Assert.That(box.ValidateText(), Is.EqualTo((Half)1234));
    });
    Assert.Throws<ArgumentException>(() => box.ValidatingType = typeof(Version));
  }
#endif

  [Test]
  public void MaskChanged_fires_once_per_change() {
    var box = new MaskedTextBox();
    var raised = 0;
    box.MaskChanged += (_, _) => ++raised;

    box.Mask = "00";
    box.Mask = "00";
    box.Mask = "000";

    Assert.That(raised, Is.EqualTo(2));
  }
}
