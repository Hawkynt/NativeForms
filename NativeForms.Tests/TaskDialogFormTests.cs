using System.Linq;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The task dialog composed from the toolkit's controls (GTK, macOS, Win32 under a dark theme): what it
/// builds for a page and how the user's clicks reach the page.
/// </summary>
[TestFixture]
internal sealed class TaskDialogFormTests {
  private HeadlessBackend _backend = null!;

  [SetUp]
  public void SetUp() {
    _backend = new();
    TaskDialog.UseOwnerDrawn = true;
  }

  [TearDown]
  public void TearDown() {
    TaskDialog.UseOwnerDrawn = null;
    TaskDialogForm.ConfiguredForTest = null;
  }

  private TaskDialogButton Show(TaskDialogPage page, Action<TaskDialogForm, HeadlessWindowPeer> script) {
    TaskDialogForm.ConfiguredForTest = form => _backend.ModalAction = window => script(form, window);
    return TaskDialog.ShowDialog(_backend, null, page, TaskDialogStartupLocation.CenterScreen);
  }

  private static void Press(TaskDialogForm form, int id) {
    if (form.ButtonControl(id) is not { } control)
      Assert.Fail($"no button {id}");
    else
      control.PerformClick();
  }

  [Test]
  public void Custom_buttons_come_first_then_the_standard_ones_in_the_platforms_order() {
    var page = new TaskDialogPage { Buttons = { TaskDialogButton.Cancel, TaskDialogButton.No, new TaskDialogButton("&Later"), TaskDialogButton.Yes } };
    int[] ids = [];

    this.Show(page, (form, _) => {
      ids = form.ButtonIds.ToArray();
      Press(form, 2);
    });

    Assert.That(ids, Is.EqualTo(new[] { 100, 6, 7, 2 }));
  }

  [Test]
  public void A_page_without_buttons_shows_an_OK() {
    int[] ids = [];

    var result = this.Show(new TaskDialogPage { Text = "Done." }, (form, _) => {
      ids = form.ButtonIds.ToArray();
      Press(form, 1);
    });

    Assert.Multiple(() => {
      Assert.That(ids, Is.EqualTo(new[] { 1 }));
      Assert.That(result == TaskDialogButton.OK);
    });
  }

  [Test]
  public void A_clicked_button_closes_with_its_result() {
    var no = TaskDialogButton.No;

    var result = this.Show(new TaskDialogPage { Buttons = { TaskDialogButton.Yes, no } }, (form, _) => Press(form, 7));

    Assert.That(result, Is.SameAs(no));
  }

  [Test]
  public void A_button_that_may_not_close_leaves_the_window_open() {
    var keep = new TaskDialogButton("Keep", allowCloseDialog: false);
    var clicks = 0;
    keep.Click += (_, _) => ++clicks;
    var closeCount = -1;

    var result = this.Show(new TaskDialogPage { Buttons = { keep, TaskDialogButton.OK } }, (form, window) => {
      Press(form, 100);
      closeCount = window.CloseCount;
      Press(form, 1);
    });

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(closeCount, Is.Zero);
      Assert.That(result == TaskDialogButton.OK);
    });
  }

  [Test]
  public void Command_links_show_their_caption_and_note_and_close_with_themselves() {
    var link = new TaskDialogCommandLinkButton("&Install", "Puts the program on this computer.");
    string? description = null;

    var result = this.Show(new TaskDialogPage { Buttons = { link, TaskDialogButton.Cancel } }, (form, _) => {
      var control = (TaskDialogCommandLink)form.ButtonControl(100)!;
      description = control.Description;
      Press(form, 100);
    });

    Assert.Multiple(() => {
      Assert.That(description, Is.EqualTo("Puts the program on this computer."));
      Assert.That(result, Is.SameAs(link));
    });
  }

  [Test]
  public void The_close_box_is_refused_unless_cancelling_is_allowed() {
    var stillOpen = false;

    var result = this.Show(new TaskDialogPage { Buttons = { TaskDialogButton.OK } }, (form, window) => {
      window.Close();
      stillOpen = window.Shown;
      Press(form, 1);
    });

    Assert.Multiple(() => {
      Assert.That(stillOpen, "without AllowCancel or a Cancel button the close box does nothing");
      Assert.That(result == TaskDialogButton.OK);
    });
  }

  [Test]
  public void The_close_box_cancels_when_allowed() {
    var result = this.Show(new TaskDialogPage { AllowCancel = true, Buttons = { TaskDialogButton.OK } }, (_, window) => window.Close());

    Assert.That(result == TaskDialogButton.Cancel);
  }

  [Test]
  public void The_Help_button_raises_HelpRequest_and_stays() {
    var help = 0;
    var page = new TaskDialogPage { Buttons = { TaskDialogButton.Help, TaskDialogButton.OK } };
    page.HelpRequest += (_, _) => ++help;

    var result = this.Show(page, (form, _) => {
      Press(form, 9);
      Press(form, 1);
    });

    Assert.Multiple(() => {
      Assert.That(help, Is.EqualTo(1));
      Assert.That(result == TaskDialogButton.OK);
    });
  }

  [Test]
  public void Radio_buttons_report_the_users_choice() {
    var two = new TaskDialogRadioButton("Two");
    var changes = 0;
    two.CheckedChanged += (_, _) => ++changes;
    var page = new TaskDialogPage { RadioButtons = { new TaskDialogRadioButton("One") { Checked = true }, two }, Buttons = { TaskDialogButton.OK } };

    this.Show(page, (form, _) => {
      form.RadioControl(201)!.Checked = true;
      Press(form, 1);
    });

    Assert.Multiple(() => {
      Assert.That(two.Checked);
      Assert.That(changes, Is.EqualTo(1));
    });
  }

  [Test]
  public void Checking_a_radio_button_in_code_moves_the_control() {
    var two = new TaskDialogRadioButton("Two");
    var page = new TaskDialogPage { RadioButtons = { new TaskDialogRadioButton("One") { Checked = true }, two }, Buttons = { TaskDialogButton.OK } };
    var shown = false;

    this.Show(page, (form, _) => {
      two.Checked = true;
      shown = form.RadioControl(201)!.Checked && !form.RadioControl(200)!.Checked;
      Press(form, 1);
    });

    Assert.That(shown);
  }

  [Test]
  public void The_verification_box_reports_its_state() {
    var verification = new TaskDialogVerificationCheckBox("Don't ask again");
    var page = new TaskDialogPage { Verification = verification, Buttons = { TaskDialogButton.OK } };

    this.Show(page, (form, _) => {
      form.VerificationControl!.Checked = true;
      Press(form, 1);
    });

    Assert.That(verification.Checked);
  }

  [Test]
  public void The_expander_shows_and_hides_its_text() {
    var expander = new TaskDialogExpander("The whole story") { CollapsedButtonText = "More", ExpandedButtonText = "Less" };
    var page = new TaskDialogPage { Text = "Short", Expander = expander, Buttons = { TaskDialogButton.OK } };
    bool before = true, after = false;
    string? caption = null;

    this.Show(page, (form, _) => {
      before = form.ExpandedInformationShown;
      form.DisclosureControl!.PerformClick();
      after = form.ExpandedInformationShown;
      caption = form.DisclosureControl!.Caption;
      Press(form, 1);
    });

    Assert.Multiple(() => {
      Assert.That(before, Is.False);
      Assert.That(after);
      Assert.That(caption, Is.EqualTo("Less"));
      Assert.That(expander.Expanded);
    });
  }

  [Test]
  public void The_expander_uses_the_toolkits_caption_when_the_page_gives_none() {
    string? caption = null;

    this.Show(new TaskDialogPage { Expander = new TaskDialogExpander("x"), Buttons = { TaskDialogButton.OK } }, (form, _) => {
      caption = form.DisclosureControl!.Caption;
      Press(form, 1);
    });

    Assert.That(caption, Is.EqualTo(Strings.TaskDialogShowDetails));
  }

  [Test]
  public void A_marquee_progress_bar_animates_and_a_normal_one_shows_its_value() {
    var bar = new TaskDialogProgressBar(TaskDialogProgressBarState.Marquee);
    var page = new TaskDialogPage { ProgressBar = bar, Buttons = { TaskDialogButton.Cancel } };
    ProgressBarStyle first = default, second = default;
    var value = 0;

    this.Show(page, (form, _) => {
      first = form.ProgressBarControl!.Style;
      bar.State = TaskDialogProgressBarState.Normal;
      bar.Value = 40;
      second = form.ProgressBarControl!.Style;
      value = form.ProgressBarControl.Value;
      Press(form, 2);
    });

    Assert.Multiple(() => {
      Assert.That(first, Is.EqualTo(ProgressBarStyle.Marquee));
      Assert.That(second, Is.EqualTo(ProgressBarStyle.Blocks));
      Assert.That(value, Is.EqualTo(40));
    });
  }

  [Test]
  public void Texts_follow_the_page_while_it_shows() {
    var page = new TaskDialogPage { Heading = "Copying", Text = "1 of 3", Footnote = "Slow", Buttons = { TaskDialogButton.OK } };
    string heading = "", text = "", footnote = "", caption = "";

    this.Show(page, (form, _) => {
      page.Heading = "Copied";
      page.Text = "3 of 3";
      page.Footnote!.Text = "Done";
      page.Caption = "Copy";
      (heading, text, footnote, caption) = (form.HeadingText, form.ContentText, form.FootnoteText, form.Text);
      Press(form, 1);
    });

    Assert.Multiple(() => {
      Assert.That(heading, Is.EqualTo("Copied"));
      Assert.That(text, Is.EqualTo("3 of 3"));
      Assert.That(footnote, Is.EqualTo("Done"));
      Assert.That(caption, Is.EqualTo("Copy"));
    });
  }

  [Test]
  public void Links_show_as_their_text_and_report_their_href() {
    var page = new TaskDialogPage { EnableLinks = true, Text = "Read <a href=\"https://example.org/x\">the manual</a> first.", Buttons = { TaskDialogButton.OK } };
    string? href = null, shown = null;
    page.LinkClicked += (_, e) => href = e.LinkHref;

    this.Show(page, (form, _) => {
      shown = form.ContentTextBlock!.DisplayText;
      form.ContentTextBlock.ClickLink("https://example.org/x");
      Press(form, 1);
    });

    Assert.Multiple(() => {
      Assert.That(shown, Is.EqualTo("Read the manual first."));
      Assert.That(href, Is.EqualTo("https://example.org/x"));
    });
  }

  [Test]
  public void Without_EnableLinks_anchors_are_text() {
    var words = new List<TaskDialogTextBlock.Word>();

    TaskDialogTextBlock.Parse("a <a href=\"x\">b</a>", false, words);

    Assert.That(words.Select(w => w.Text), Is.EqualTo(new[] { "a", "<a", "href=\"x\">b</a>" }));
  }

  [Test]
  public void Punctuation_after_a_link_stays_attached_to_it() {
    var words = new List<TaskDialogTextBlock.Word>();

    TaskDialogTextBlock.Parse("Read <a href=\"m\">the manual</a>! Now.", true, words);

    Assert.That(words, Is.EqualTo(new TaskDialogTextBlock.Word[] {
      new("Read", null, false), new("the", "m", false), new("manual", "m", false), new("!", null, true), new("Now.", null, false),
    }));
  }

  [Test]
  public void Navigation_replaces_the_controls_with_the_new_pages() {
    var next = new TaskDialogButton("Next");
    var first = new TaskDialogPage { Heading = "One", Buttons = { next } };
    var second = new TaskDialogPage { Heading = "Two", Buttons = { TaskDialogButton.Close } };
    next.Click += (_, _) => first.Navigate(second);
    var created = 0;
    second.Created += (_, _) => ++created;
    string heading = "";
    int[] ids = [];

    var result = this.Show(first, (form, _) => {
      Press(form, 100);
      heading = form.HeadingText;
      ids = form.ButtonIds.ToArray();
      Press(form, 8);
    });

    Assert.Multiple(() => {
      Assert.That(heading, Is.EqualTo("Two"));
      Assert.That(ids, Is.EqualTo(new[] { 8 }));
      Assert.That(created, Is.EqualTo(1));
      Assert.That(result == TaskDialogButton.Close);
    });
  }

  [Test]
  public void Disabling_a_button_disables_its_control() {
    var ok = TaskDialogButton.OK;
    var enabled = true;

    this.Show(new TaskDialogPage { Buttons = { ok, TaskDialogButton.Cancel } }, (form, _) => {
      ok.Enabled = false;
      enabled = form.ButtonControl(1)!.Enabled;
      Press(form, 2);
    });

    Assert.That(enabled, Is.False);
  }

  [Test]
  public void The_default_button_takes_Enter() {
    var page = new TaskDialogPage { Buttons = { TaskDialogButton.Yes, TaskDialogButton.No } };
    page.DefaultButton = page.Buttons[1];
    var accepts = false;

    this.Show(page, (form, _) => {
      accepts = ReferenceEquals(form.AcceptButton, form.ButtonControl(7));
      Press(form, 7);
    });

    Assert.That(accepts);
  }

  [Test]
  public void A_shield_bar_icon_puts_the_heading_on_a_band() {
    var page = new TaskDialogPage { Heading = "Done", Icon = TaskDialogIcon.ShieldSuccessGreenBar, Buttons = { TaskDialogButton.OK } };
    var band = false;

    this.Show(page, (form, _) => {
      band = form.Controls.OfType<Panel>().Any(p => p.Controls.OfType<TaskDialogIconGlyph>().Any());
      Press(form, 1);
    });

    Assert.That(band);
  }

  [Test]
  public void The_dialog_grows_with_a_long_text() {
    int shortHeight = 0, longHeight = 0;

    this.Show(new TaskDialogPage { Text = "Short.", Buttons = { TaskDialogButton.OK } }, (form, _) => {
      shortHeight = form.ClientSize.Height;
      Press(form, 1);
    });
    this.Show(new TaskDialogPage { Text = string.Join(' ', Enumerable.Repeat("word", 200)), Buttons = { TaskDialogButton.OK } }, (form, _) => {
      longHeight = form.ClientSize.Height;
      Press(form, 1);
    });

    Assert.That(longHeight, Is.GreaterThan(shortHeight));
  }
}
