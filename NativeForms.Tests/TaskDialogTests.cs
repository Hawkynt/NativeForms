using System.Linq;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The task dialog's rules, which live in the core: results, the close veto, help, events and their order,
/// live updates, navigation and validation — driven through a peer that answers as Win32's dialog does.
/// </summary>
[TestFixture]
internal sealed class TaskDialogTests {
  private HeadlessBackend _backend = null!;
  private RecordingTaskDialogPeer _peer = null!;

  [SetUp]
  public void SetUp() {
    _peer = new();
    _backend = new() { TaskDialogFactory = () => _peer };
    TaskDialog.UseOwnerDrawn = false;
  }

  [TearDown]
  public void TearDown() => TaskDialog.UseOwnerDrawn = null;

  private TaskDialogButton Show(TaskDialogPage page, Action<RecordingTaskDialogPeer>? script = null) {
    _peer.Script = script;
    return TaskDialog.ShowDialog(_backend, null, page, TaskDialogStartupLocation.CenterScreen);
  }

  [Test]
  public void The_clicked_standard_button_of_the_page_is_the_result() {
    var yes = TaskDialogButton.Yes;
    var page = new TaskDialogPage { Heading = "Save?", Buttons = { yes, TaskDialogButton.No } };

    var result = this.Show(page, p => p.UserClicks(6));

    Assert.Multiple(() => {
      Assert.That(result, Is.SameAs(yes));
      Assert.That(result == TaskDialogButton.Yes, "standard buttons compare by their result");
      Assert.That(page.BoundDialog, Is.Null, "the page is released once the dialog closes");
    });
  }

  [Test]
  public void The_content_carries_standard_ids_custom_ids_from_100_and_radio_ids_from_200() {
    var page = new TaskDialogPage {
      Caption = "Title",
      Heading = "Heading",
      Text = "Text",
      Icon = TaskDialogIcon.Warning,
      Buttons = { new TaskDialogButton("&Save"), new TaskDialogButton("Do&n't save"), TaskDialogButton.Cancel },
      RadioButtons = { new TaskDialogRadioButton("One"), new TaskDialogRadioButton("Two") { Checked = true } },
    };
    page.DefaultButton = page.Buttons[1];

    this.Show(page, _ => { });

    var content = _peer.Pages[0];
    Assert.Multiple(() => {
      Assert.That(content.Caption, Is.EqualTo("Title"));
      Assert.That(content.Icon, Is.EqualTo(TaskDialogStandardIcon.Warning));
      Assert.That(content.Buttons.Select(b => b.Id), Is.EqualTo(new[] { 100, 101, 2 }));
      Assert.That(content.Buttons.Select(b => b.StandardResult), Is.EqualTo(new[] { 0, 0, 2 }));
      Assert.That(content.DefaultButtonId, Is.EqualTo(101));
      Assert.That(content.RadioButtons.Select(r => r.Id), Is.EqualTo(new[] { 200, 201 }));
      Assert.That(content.CheckedRadioButtonId, Is.EqualTo(201));
    });
  }

  [Test]
  public void A_custom_button_is_returned_as_itself() {
    var save = new TaskDialogButton("&Save");
    var page = new TaskDialogPage { Buttons = { save, TaskDialogButton.Cancel } };

    Assert.That(this.Show(page, p => p.UserClicks(100)), Is.SameAs(save));
  }

  [Test]
  public void A_button_that_may_not_close_raises_Click_and_keeps_the_dialog_open() {
    var clicks = 0;
    var keep = new TaskDialogButton("Keep", allowCloseDialog: false);
    keep.Click += (_, _) => ++clicks;
    var page = new TaskDialogPage { Buttons = { keep, TaskDialogButton.OK } };

    var result = this.Show(page, p => {
      p.UserClicks(100);
      Assert.That(p.Closed, Is.False);
      p.UserClicks(1);
    });

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(result == TaskDialogButton.OK);
    });
  }

  [Test]
  public void Created_comes_once_when_the_dialog_shows_and_Destroyed_once_when_it_goes() {
    var log = new List<string>();
    var ok = TaskDialogButton.OK;
    ok.Click += (_, _) => log.Add("Click");
    var page = new TaskDialogPage { Buttons = { ok } };
    page.Created += (_, _) => log.Add("Created");
    page.Destroyed += (_, _) => log.Add("Destroyed");

    this.Show(page, p => p.UserClicks(1));

    Assert.That(log, Is.EqualTo(new[] { "Created", "Click", "Destroyed" }));
  }

  [Test]
  public void The_Help_button_asks_for_help_and_does_not_close() {
    var help = 0;
    var page = new TaskDialogPage { Buttons = { TaskDialogButton.Help, TaskDialogButton.Close } };
    page.HelpRequest += (_, _) => ++help;

    var result = this.Show(page, p => {
      p.UserClicks(9);
      Assert.That(p.Closed, Is.False);
      p.UserClicks(8);
    });

    Assert.Multiple(() => {
      Assert.That(help, Is.EqualTo(1));
      Assert.That(result == TaskDialogButton.Close);
    });
  }

  [Test]
  public void A_page_without_buttons_closes_with_an_OK_it_does_not_hold() {
    var page = new TaskDialogPage { Text = "Done." };

    var result = this.Show(page, p => p.UserClicks(1));

    Assert.Multiple(() => {
      Assert.That(result == TaskDialogButton.OK);
      Assert.That(result.BoundPage, Is.Null);
    });
  }

  [Test]
  public void Closing_the_window_returns_Cancel_without_raising_any_Click() {
    var clicks = 0;
    var ok = TaskDialogButton.OK;
    ok.Click += (_, _) => ++clicks;
    var page = new TaskDialogPage { AllowCancel = true, Buttons = { ok } };

    var result = this.Show(page, p => p.UserCloses());

    Assert.Multiple(() => {
      Assert.That(result == TaskDialogButton.Cancel);
      Assert.That(clicks, Is.Zero);
    });
  }

  [Test]
  public void Close_ends_the_dialog_with_Cancel_and_skips_the_Cancel_buttons_Click() {
    var clicks = 0;
    var cancel = TaskDialogButton.Cancel;
    cancel.Click += (_, _) => ++clicks;
    var page = new TaskDialogPage { Buttons = { TaskDialogButton.OK, cancel } };

    var result = this.Show(page, _ => page.BoundDialog!.Close());

    Assert.Multiple(() => {
      Assert.That(result, Is.SameAs(cancel));
      Assert.That(clicks, Is.Zero);
    });
  }

  [Test]
  public void PerformClick_presses_the_button_through_the_dialog() {
    var no = TaskDialogButton.No;
    var page = new TaskDialogPage { Buttons = { TaskDialogButton.Yes, no } };

    var result = this.Show(page, _ => no.PerformClick());

    Assert.Multiple(() => {
      Assert.That(result, Is.SameAs(no));
      Assert.That(_peer.Calls, Does.Contain("ClickButton 7"));
    });
  }

  [Test]
  public void Texts_buttons_and_the_progress_bar_update_while_the_dialog_shows() {
    var ok = TaskDialogButton.OK;
    var page = new TaskDialogPage {
      Buttons = { ok },
      ProgressBar = new TaskDialogProgressBar(),
      Footnote = "Foot",
      Expander = new TaskDialogExpander("More"),
    };

    this.Show(page, _ => {
      page.Heading = "Copying";
      page.Text = "3 of 10";
      page.Caption = "Copy";
      page.Footnote!.Text = "Almost";
      page.Expander!.Text = "Details";
      page.Icon = TaskDialogIcon.Information;
      ok.Enabled = false;
      ok.ShowShieldIcon = true;
      page.ProgressBar!.Value = 30;
      page.ProgressBar.State = TaskDialogProgressBarState.Marquee;
    });

    Assert.That(_peer.Calls, Is.SupersetOf(new[] {
      "SetText Heading Copying",
      "SetText Text 3 of 10",
      "SetText Caption Copy",
      "SetText Footnote Almost",
      "SetText ExpandedInformation Details",
      "SetIcon False Information",
      "SetButtonEnabled 1 False",
      "SetButtonShield 1 True",
      "SetProgressBar Normal 0 100 30 0",
      "SetProgressBar Marquee 0 100 30 0",
    }));
  }

  [Test]
  public void Properties_that_shape_the_page_cannot_change_while_it_shows() {
    var page = new TaskDialogPage { Buttons = { TaskDialogButton.OK } };

    this.Show(page, _ => {
      Assert.Throws<InvalidOperationException>(() => page.AllowCancel = true);
      Assert.Throws<InvalidOperationException>(() => page.Buttons.Add("More"));
      Assert.Throws<InvalidOperationException>(() => page.Buttons[0].Visible = false);
      Assert.Throws<InvalidOperationException>(() => page.ProgressBar = new TaskDialogProgressBar());
    });
  }

  [Test]
  public void A_radio_button_the_user_selects_raises_CheckedChanged_on_the_old_and_the_new_one() {
    var log = new List<string>();
    var one = new TaskDialogRadioButton("One") { Checked = true };
    var two = new TaskDialogRadioButton("Two");
    one.CheckedChanged += (_, _) => log.Add($"one {one.Checked}");
    two.CheckedChanged += (_, _) => log.Add($"two {two.Checked}");
    var page = new TaskDialogPage { RadioButtons = { one, two }, Buttons = { TaskDialogButton.OK } };

    this.Show(page, p => p.Events.OnRadioButtonClicked(201));

    Assert.Multiple(() => {
      Assert.That(log, Is.EqualTo(new[] { "one False", "two True" }));
      Assert.That(two.Checked && !one.Checked);
    });
  }

  [Test]
  public void Checking_a_radio_button_in_code_selects_it_in_the_dialog() {
    var two = new TaskDialogRadioButton("Two");
    var page = new TaskDialogPage { RadioButtons = { new TaskDialogRadioButton("One"), two }, Buttons = { TaskDialogButton.OK } };

    this.Show(page, _ => two.Checked = true);

    Assert.Multiple(() => {
      Assert.That(_peer.Calls, Does.Contain("ClickRadioButton 201"));
      Assert.That(two.Checked);
    });
  }

  [Test]
  public void A_radio_button_cannot_be_unchecked_while_the_page_shows() {
    var one = new TaskDialogRadioButton("One") { Checked = true };
    var page = new TaskDialogPage { RadioButtons = { one }, Buttons = { TaskDialogButton.OK } };

    this.Show(page, _ => Assert.Throws<InvalidOperationException>(() => one.Checked = false));
  }

  [Test]
  public void The_verification_box_and_the_expander_report_what_the_user_did() {
    var verification = new TaskDialogVerificationCheckBox("Don't ask again");
    var expander = new TaskDialogExpander("Details");
    int verified = 0, expanded = 0;
    verification.CheckedChanged += (_, _) => ++verified;
    expander.ExpandedChanged += (_, _) => ++expanded;
    var page = new TaskDialogPage { Verification = verification, Expander = expander, Buttons = { TaskDialogButton.OK } };

    this.Show(page, p => {
      p.Events.OnVerificationClicked(true);
      p.Events.OnExpandoButtonClicked(true);
    });

    Assert.Multiple(() => {
      Assert.That(verification.Checked && expander.Expanded);
      Assert.That(verified, Is.EqualTo(1));
      Assert.That(expanded, Is.EqualTo(1));
      Assert.That(_peer.Pages[0].VerificationText, Is.EqualTo("Don't ask again"));
      Assert.That(_peer.Pages[0].ExpandedInformation, Is.EqualTo("Details"));
    });
  }

  [Test]
  public void A_link_click_reaches_the_page() {
    string? href = null;
    var page = new TaskDialogPage { EnableLinks = true, Text = "See <a href=\"docs\">docs</a>.", Buttons = { TaskDialogButton.OK } };
    page.LinkClicked += (_, e) => href = e.LinkHref;

    this.Show(page, p => p.Events.OnHyperlinkClicked("docs"));

    Assert.That(href, Is.EqualTo("docs"));
  }

  [Test]
  public void Navigating_ends_the_old_page_starts_the_new_one_and_returns_its_button() {
    var log = new List<string>();
    var next = new TaskDialogButton("Next", allowCloseDialog: true);
    var finish = TaskDialogButton.Close;
    var first = new TaskDialogPage { Heading = "First", Buttons = { next } };
    var second = new TaskDialogPage { Heading = "Second", Buttons = { finish } };
    first.Destroyed += (_, _) => log.Add("first Destroyed");
    second.Created += (_, _) => log.Add("second Created");
    second.Destroyed += (_, _) => log.Add("second Destroyed");
    next.Click += (_, _) => first.Navigate(second);

    var result = this.Show(first, p => {
      p.UserClicks(100);
      Assert.That(p.Closed, Is.False, "the button that navigated does not close the dialog");
      p.UserClicks(8);
    });

    Assert.Multiple(() => {
      Assert.That(result, Is.SameAs(finish));
      Assert.That(log, Is.EqualTo(new[] { "first Destroyed", "second Created", "second Destroyed" }));
      Assert.That(_peer.Pages.Select(c => c.Heading), Is.EqualTo(new[] { "First", "Second" }));
      Assert.That(first.BoundDialog, Is.Null);
    });
  }

  [Test]
  public void A_page_that_mixes_custom_buttons_and_command_links_is_refused() {
    var page = new TaskDialogPage { Buttons = { new TaskDialogButton("A"), new TaskDialogCommandLinkButton("B") } };

    Assert.Throws<InvalidOperationException>(() => this.Show(page));
  }

  [Test]
  public void A_page_with_two_checked_radio_buttons_is_refused() {
    var page = new TaskDialogPage {
      RadioButtons = { new TaskDialogRadioButton("A") { Checked = true }, new TaskDialogRadioButton("B") { Checked = true } },
    };

    Assert.Throws<InvalidOperationException>(() => this.Show(page));
  }

  [Test]
  public void A_button_cannot_sit_in_two_collections() {
    var ok = TaskDialogButton.OK;
    _ = new TaskDialogPage { Buttons = { ok } };

    Assert.Throws<InvalidOperationException>(() => _ = new TaskDialogPage { Buttons = { ok } });
  }

  [Test]
  public void Hidden_buttons_are_not_shown_but_stay_on_the_page() {
    var hidden = new TaskDialogButton("Hidden") { Visible = false };
    var page = new TaskDialogPage { Buttons = { hidden, new TaskDialogButton("Shown") } };

    this.Show(page, p => p.UserClicks(101));

    Assert.That(_peer.Pages[0].Buttons.Select(b => b.Text), Is.EqualTo(new[] { "Shown" }));
  }

  [Test]
  public void Showing_an_already_shown_page_is_refused() {
    var page = new TaskDialogPage { Buttons = { TaskDialogButton.OK } };

    this.Show(page, _ => Assert.Throws<InvalidOperationException>(
        () => TaskDialog.ShowDialog(_backend, null, page, TaskDialogStartupLocation.CenterScreen)));
  }

  [Test]
  public void An_empty_caption_shows_the_programs_name() {
    this.Show(new TaskDialogPage { Buttons = { TaskDialogButton.OK } }, _ => { });

    Assert.That(_peer.Pages[0].Caption, Is.EqualTo(Path.GetFileName(Environment.ProcessPath) ?? string.Empty));
  }

  [Test]
  public void The_owner_window_owns_the_dialog_and_centres_it() {
    var owner = new Form();
    owner.RealizeWindow(_backend);
    _peer.Script = _ => { };

    TaskDialog.ShowDialog(_backend, owner, new TaskDialogPage { Buttons = { TaskDialogButton.OK } }, TaskDialogStartupLocation.CenterOwner);

    Assert.Multiple(() => {
      Assert.That(_peer.Owner, Is.SameAs(owner.WindowPeer));
      Assert.That(_peer.Pages[0].CenterOwner);
    });
  }

  [Test]
  public void Without_a_platform_dialog_the_composed_one_is_used() {
    var backend = new HeadlessBackend();
    TaskDialogForm? shown = null;
    TaskDialogForm.ConfiguredForTest = form => {
      shown = form;
      backend.ModalAction = _ => ((Button)form.ButtonControl(1)!).PerformClick();
    };
    try {
      var result = TaskDialog.ShowDialog(backend, null, new TaskDialogPage { Text = "Hi" }, TaskDialogStartupLocation.CenterScreen);

      Assert.Multiple(() => {
        Assert.That(shown, Is.Not.Null);
        Assert.That(result == TaskDialogButton.OK);
      });
    } finally {
      TaskDialogForm.ConfiguredForTest = null;
    }
  }
}
