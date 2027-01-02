using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The caption, taskbar, chrome, key-preview, activation and lifecycle members of <see cref="Form"/> that a
/// WinForms form uses (#455): buffered before the window exists, flushed into it, forwarded live, and the peer's
/// notices raised as the WinForms events.
/// </summary>
[TestFixture]
internal sealed class FormWindowSettingsTests {
  private static HeadlessWindowPeer Realize(Form form, HeadlessBackend? backend = null) {
    backend ??= new HeadlessBackend();
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessWindowPeer>().Single();
  }

  // --- FormClosed and its reason ---------------------------------------------------------------------

  [Test]
  public void Given_AUserClose_When_TheFormClosed_Then_FormClosedCarriesUserClosing() {
    var form = new Form();
    CloseReason? reason = null;
    form.FormClosed += (_, e) => reason = e.CloseReason;
    var peer = Realize(form);

    peer.RaiseCloseRequested();
    peer.RaiseClosed();

    Assert.That(reason, Is.EqualTo(CloseReason.UserClosing));
  }

  [Test]
  public void Given_Close_When_TheFormClosed_Then_FormClosedCarriesProgrammaticClosing() {
    var form = new Form();
    CloseReason? reason = null;
    form.FormClosed += (_, e) => reason = e.CloseReason;
    Realize(form);

    form.Close();

    Assert.That(reason, Is.EqualTo(CloseReason.ProgrammaticClosing));
  }

  // --- Shown -----------------------------------------------------------------------------------------

  [Test]
  public void Given_Shown_When_TheFormIsShown_Then_ItFiresOnceAfterLoadAndAfterTheFirstPaint() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var order = new List<string>();
    form.Load += (_, _) => order.Add("load");
    form.Shown += (_, _) => order.Add("shown");
    HeadlessWindowPeer? peer = null;
    backend.RunAction = () => {
      peer = backend.Created.OfType<HeadlessWindowPeer>().Single();
      order.Add("loop");
    };

    // The fake paints at once unless told to wait; wait, so the order is the real one.
    form.HandleCreated += (_, _) => ((HeadlessWindowPeer)form.WindowPeer!).DefersPaint = true;
    Application.Run(form, backend);
    Assert.That(order, Is.EqualTo(new[] { "load", "loop" }), "not before the window painted");

    peer!.FirePainted();
    peer.FirePainted();

    Assert.That(order, Is.EqualTo(new[] { "load", "loop", "shown" }));
  }

  [Test]
  public void Given_AFormShownTwice_When_ItIsShownAgain_Then_ShownDoesNotFireAgain() {
    var backend = new HeadlessBackend { ModalAction = static window => window.Close() };
    var form = new Form();
    var shown = 0;
    var loads = 0;
    form.Load += (_, _) => ++loads;
    form.Shown += (_, _) => ++shown;

    form.ShowDialog(null, backend);
    form.ShowDialog(null, backend);

    Assert.Multiple(() => {
      Assert.That(loads, Is.EqualTo(2), "Load fires on every show");
      Assert.That(shown, Is.EqualTo(1), "Shown only on the first");
    });
  }

  [Test]
  public void Given_AFormClosedBeforeItPainted_When_ThePaintComes_Then_ShownIsNotRaised() {
    var form = new Form();
    var shown = 0;
    form.Shown += (_, _) => ++shown;
    form.HandleCreated += (_, _) => ((HeadlessWindowPeer)form.WindowPeer!).DefersPaint = true;
    var peer = Realize(form);

    form.Close();
    form.DisposePeerTree();
    peer.FirePainted();

    Assert.That(shown, Is.Zero);
  }

  // --- Activation ------------------------------------------------------------------------------------

  [Test]
  public void Given_ThePeerActivates_When_ItDeactivates_Then_ActivatedAndDeactivateFollowAndActiveFormTracksIt() {
    var form = new Form();
    var events = new List<string>();
    form.Activated += (_, _) => events.Add("activated");
    form.Deactivate += (_, _) => events.Add("deactivate");
    var peer = Realize(form);

    peer.FireActivated();
    peer.FireActivated();
    var active = Form.ActiveForm;
    peer.FireDeactivated();

    Assert.Multiple(() => {
      Assert.That(events, Is.EqualTo(new[] { "activated", "deactivate" }), "a repeated activation is not raised twice");
      Assert.That(active, Is.SameAs(form));
      Assert.That(Form.ActiveForm, Is.Null);
    });
  }

  // --- KeyPreview ------------------------------------------------------------------------------------

  [Test]
  public void Given_KeyPreview_When_TheFormHandlesKeyDown_Then_TheFocusedTextBoxNeverSeesTheKey() {
    var form = new Form { KeyPreview = true };
    var box = new TextBox();
    form.Controls.Add(box);
    var formKeys = new List<Keys>();
    var boxKeys = 0;
    form.KeyDown += (_, e) => {
      formKeys.Add(e.KeyCode);
      e.Handled = e.KeyCode == Keys.F5;
    };
    box.KeyDown += (_, _) => ++boxKeys;
    Realize(form);
    var editor = (HeadlessTextBoxPeer)box.Peer!;

    var handled = editor.SimulateKeyDown(Keys.F5);
    var passed = editor.SimulateKeyDown(Keys.A);

    Assert.Multiple(() => {
      Assert.That(handled, Is.True, "the native editor is told the key was consumed");
      Assert.That(passed, Is.False);
      Assert.That(formKeys, Is.EqualTo(new[] { Keys.F5, Keys.A }), "the form sees every key first");
      Assert.That(boxKeys, Is.EqualTo(1), "only the key the form left reaches the box");
    });
  }

  [Test]
  public void Given_KeyPreview_When_AnOwnerDrawnControlGetsKeys_Then_TheFormPreviewsDownPressAndUp() {
    var form = new Form { KeyPreview = true };
    var list = new ListView { Bounds = new(0, 0, 100, 100) };
    form.Controls.Add(list);
    var seen = new List<string>();
    form.KeyDown += (_, e) => seen.Add("form down " + e.KeyCode);
    form.KeyPress += (_, e) => {
      seen.Add("form press " + e.KeyChar);
      e.Handled = true;
    };
    form.KeyUp += (_, e) => seen.Add("form up " + e.KeyCode);
    list.KeyDown += (_, e) => seen.Add("list down " + e.KeyCode);
    list.KeyPress += (_, e) => seen.Add("list press " + e.KeyChar);
    list.KeyUp += (_, e) => seen.Add("list up " + e.KeyCode);
    Realize(form);
    list.Focus();
    var canvas = (HeadlessCanvasPeer)list.Peer!;

    canvas.RaiseKeyDown(Keys.B);
    canvas.RaiseKeyPress('b');
    canvas.RaiseKeyUp(Keys.B);

    Assert.That(seen, Is.EqualTo(new[] { "form down B", "list down B", "form press b", "form up B", "list up B" }));
  }

  [Test]
  public void Given_NoKeyPreview_When_AControlGetsAKey_Then_TheFormDoesNotSeeIt() {
    var form = new Form();
    var box = new TextBox();
    form.Controls.Add(box);
    var formKeys = 0;
    form.KeyDown += (_, _) => ++formKeys;
    Realize(form);

    ((HeadlessTextBoxPeer)box.Peer!).SimulateKeyDown(Keys.A);

    Assert.That(formKeys, Is.Zero);
  }

  // --- Caption ---------------------------------------------------------------------------------------

  [Test]
  public void Given_ControlBoxOff_When_Realized_Then_ThePeerDropsTheSystemMenuAndIsToldOfLaterChanges() {
    var form = new Form { ControlBox = false };
    var peer = Realize(form);
    Assert.That(peer.ControlBox, Is.False);

    form.ControlBox = true;

    Assert.Multiple(() => {
      Assert.That(peer.ControlBox, Is.True);
      Assert.That(peer.Calls.Count(c => c.StartsWith("controlBox=", StringComparison.Ordinal)), Is.EqualTo(2));
    });
  }

  [Test]
  public void Given_ADefaultForm_When_Realized_Then_NoneOfTheNewSettingsIsPushed() {
    var peer = Realize(new Form());

    Assert.That(peer.Calls, Has.None.Matches<string>(c => c.Split('=')[0] is "controlBox" or "helpButton" or "showIcon" or "showInTaskbar"
      or "sizeGrip" or "transparencyKey" or "screenCapture" or "maximizedBounds" or "chrome" or "corners"));
  }

  [Test]
  public void Given_HelpButton_When_TheCaptionBoxesAreOn_Then_ItAppearsOnlyOnceBothAreOff() {
    var form = new Form { HelpButton = true };
    var peer = Realize(form);
    Assert.That(peer.HelpButton, Is.False, "Windows shows the help button only without minimize and maximize");

    form.MinimizeBox = false;
    Assert.That(peer.HelpButton, Is.False);
    form.MaximizeBox = false;
    Assert.That(peer.HelpButton, Is.True);

    form.HelpButton = false;
    Assert.That(peer.HelpButton, Is.False);
  }

  [Test]
  public void Given_HelpButtonClicked_When_TheUserClicksIt_Then_TheHandlerRunsAndCanCancelTheHelpMode() {
    var form = new Form { HelpButton = true, MinimizeBox = false, MaximizeBox = false };
    var clicks = 0;
    form.HelpButtonClicked += (_, e) => {
      ++clicks;
      e.Cancel = true;
    };
    var peer = Realize(form);

    var cancelled = peer.FireHelpButtonClicked();

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(cancelled, Is.True);
    });
  }

  [Test]
  public void Given_ContextHelp_When_TheClickLandsOnAControl_Then_ItsHelpRequestedIsRaised() {
    var form = new Form();
    var button = new Button();
    form.Controls.Add(button);
    Point? asked = null;
    button.HelpRequested += (_, e) => {
      asked = e.MousePos;
      e.Handled = true;
    };
    Realize(form);

    var handled = form.ProcessContextHelp(button.Handle, new(40, 50));

    Assert.Multiple(() => {
      Assert.That(handled, Is.True);
      Assert.That(asked, Is.EqualTo(new Point(40, 50)));
    });
  }

  [Test]
  public void Given_AnIcon_When_Assigned_Then_ThePeerGetsItsFirstFrameAndSetIconFillsIt() {
    var pixels = new[] { unchecked((int)0xFF112233), unchecked((int)0xFF445566) };
    var form = new Form { Icon = new AnimatedImage(new DecodedImage(2, 1, [new ImageFrame(pixels, 0)])) };
    var peer = Realize(form);
    Assert.That(peer.IconPixels, Is.EqualTo(pixels));

    form.SetIcon(1, 1, [unchecked((int)0xFF778899)]);

    Assert.Multiple(() => {
      Assert.That(form.Icon, Has.Property(nameof(IImage.Width)).EqualTo(1));
      Assert.That(peer.IconPixels, Is.EqualTo(new[] { unchecked((int)0xFF778899) }));
    });
  }

  [Test]
  public void Given_ShowIconAndShowInTaskbarOff_When_Realized_Then_ThePeerIsTold() {
    var form = new Form { ShowIcon = false, ShowInTaskbar = false };
    var peer = Realize(form);

    Assert.Multiple(() => {
      Assert.That(peer.ShowIcon, Is.False);
      Assert.That(peer.ShowInTaskbar, Is.False);
    });

    form.ShowInTaskbar = true;
    Assert.That(peer.ShowInTaskbar, Is.True);
  }

  // --- Size grip -------------------------------------------------------------------------------------

  [Test]
  public void Given_SizeGripStyleShow_When_TheFrameStopsBeingSizable_Then_TheGripGoes() {
    var form = new Form { SizeGripStyle = SizeGripStyle.Show };
    var peer = Realize(form);
    Assert.That(peer.SizeGrip, Is.True);

    form.FormBorderStyle = FormBorderStyle.FixedDialog;

    Assert.That(peer.SizeGrip, Is.False);
  }

  [Test]
  public void Given_SizeGripStyleAuto_When_TheFormIsShownModally_Then_OnlyTheDialogHasAGrip() {
    var modeless = Realize(new Form());
    var gripWhileModal = false;
    var backend = new HeadlessBackend {
      ModalAction = window => {
        gripWhileModal = ((HeadlessWindowPeer)window).SizeGrip;
        window.Close();
      },
    };

    new Form().ShowDialog(null, backend);

    Assert.Multiple(() => {
      Assert.That(modeless.SizeGrip, Is.False);
      Assert.That(gripWhileModal, Is.True);
    });
  }

  [Test]
  public void Given_AnUndefinedEnumValue_When_Assigned_Then_TheSettersThrow() {
    var form = new Form();

    Assert.Multiple(() => {
      Assert.Throws<InvalidEnumArgumentException>(() => form.SizeGripStyle = (SizeGripStyle)9);
      Assert.Throws<InvalidEnumArgumentException>(() => form.FormScreenCaptureMode = (ScreenCaptureMode)9);
      Assert.Throws<InvalidEnumArgumentException>(() => form.FormCornerPreference = (FormCornerPreference)9);
    });
  }

  // --- Window appearance -----------------------------------------------------------------------------

  [Test]
  public void Given_TransparencyKeyAndCaptureMode_When_Realized_Then_ThePeerGetsThemAndLaterChanges() {
    var form = new Form { TransparencyKey = Color.Magenta, FormScreenCaptureMode = ScreenCaptureMode.HideContent };
    var peer = Realize(form);

    Assert.Multiple(() => {
      Assert.That(peer.TransparencyKey, Is.EqualTo(Color.Magenta));
      Assert.That(peer.ScreenCaptureMode, Is.EqualTo(ScreenCaptureMode.HideContent));
    });

    form.TransparencyKey = Color.Empty;
    form.FormScreenCaptureMode = ScreenCaptureMode.HideWindow;

    Assert.Multiple(() => {
      Assert.That(peer.TransparencyKey, Is.EqualTo(Color.Empty));
      Assert.That(peer.ScreenCaptureMode, Is.EqualTo(ScreenCaptureMode.HideWindow));
    });
  }

  [Test]
  public void Given_TheChromeMembers_When_Changed_Then_ThePeerGetsThemAndEachRaisesItsChangedEvent() {
    var form = new Form();
    var changed = new List<string>();
    form.FormBorderColorChanged += (_, _) => changed.Add("border");
    form.FormCaptionBackColorChanged += (_, _) => changed.Add("caption");
    form.FormCaptionTextColorChanged += (_, _) => changed.Add("text");
    form.FormCornerPreferenceChanged += (_, _) => changed.Add("corners");
    form.FormBorderColor = Color.Red;
    var peer = Realize(form);
    Assert.That(peer.ChromeColors, Is.EqualTo((Color.Red, Color.Empty, Color.Empty)), "flushed on realization");

    form.FormCaptionBackColor = Color.Navy;
    form.FormCaptionTextColor = Color.White;
    form.FormCaptionTextColor = Color.White;
    form.FormCornerPreference = FormCornerPreference.DoNotRound;

    Assert.Multiple(() => {
      Assert.That(peer.ChromeColors, Is.EqualTo((Color.Red, Color.Navy, Color.White)));
      Assert.That(peer.CornerPreference, Is.EqualTo(FormCornerPreference.DoNotRound));
      Assert.That(changed, Is.EqualTo(new[] { "border", "caption", "text", "corners" }), "an unchanged value raises nothing");
    });
  }

  // --- Size events -----------------------------------------------------------------------------------

  [Test]
  public void Given_TheSizeLimitsAndMaximizedBounds_When_Changed_Then_TheirChangedEventsAreRaised() {
    var form = new Form();
    var changed = new List<string>();
    form.MinimumSizeChanged += (_, _) => changed.Add("min");
    form.MaximumSizeChanged += (_, _) => changed.Add("max");
    form.MaximizedBoundsChanged += (_, _) => changed.Add("maximized");
    var peer = Realize(form);

    form.MinimumSize = new(100, 80);
    form.MinimumSize = new(100, 80);
    form.MaximumSize = new(800, 600);
    form.MaximizedBounds = new(0, 0, 640, 480);

    Assert.Multiple(() => {
      Assert.That(changed, Is.EqualTo(new[] { "min", "max", "maximized" }));
      Assert.That(peer.MaximizedBounds, Is.EqualTo(new Rectangle(0, 0, 640, 480)));
    });
  }

  // --- DPI and input language ------------------------------------------------------------------------

  [Test]
  public void Given_DpiChanged_When_TheWindowMovesToAnotherDisplay_Then_TheHandlerSeesBothDpisAndCanCancel() {
    var form = new Form();
    DpiChangedEventArgs? seen = null;
    form.DpiChanged += (_, e) => {
      seen = e;
      e.Cancel = true;
    };
    var peer = Realize(form);

    var e = peer.FireDpiChanged(96, 144, new(10, 20, 300, 200));

    Assert.Multiple(() => {
      Assert.That(seen, Is.SameAs(e));
      Assert.That((e.DeviceDpiOld, e.DeviceDpiNew), Is.EqualTo((96, 144)));
      Assert.That(e.SuggestedRectangle, Is.EqualTo(new Rectangle(10, 20, 300, 200)));
      Assert.That(e.Cancel, Is.True, "the backend keeps the bounds");
    });
  }

  [Test]
  public void Given_TheInputLanguageEvents_When_TheUserSwitchesLanguage_Then_ChangingCanRefuseAndChangedReports() {
    var form = new Form();
    // The tests run with invariant globalization, as the toolkit's apps publish; a backend falls back the same way.
    var german = new InputLanguage(InputLanguage.CultureOf("de-DE"), "German", 0x0407);
    InputLanguageChangedEventArgs? changed = null;
    form.InputLanguageChanging += (_, e) => e.Cancel = e.InputLanguage.LayoutName == "German";
    form.InputLanguageChanged += (_, e) => changed = e;
    var peer = Realize(form);

    var refused = peer.FireInputLanguageChanging(german);
    peer.FireInputLanguageChanged(german);

    Assert.Multiple(() => {
      Assert.That(refused, Is.True);
      Assert.That(changed?.InputLanguage, Is.SameAs(german));
      Assert.That(changed?.Culture, Is.SameAs(german.Culture));
      Assert.That(german.LayoutName, Is.EqualTo("German"));
    });
  }

  // --- MainMenuStrip ---------------------------------------------------------------------------------

  private static (Form Form, MenuStrip First, MenuStrip Main, List<string> Saved) TwoStrips() {
    var form = new Form();
    var saved = new List<string>();
    MenuStrip Strip(string name) {
      var strip = new MenuStrip { Bounds = new(0, 0, 300, 24) };
      var file = new ToolStripMenuItem("&File");
      var save = new ToolStripMenuItem("Save") { ShortcutKeys = Keys.Control | Keys.S };
      save.Click += (_, _) => saved.Add(name);
      file.DropDownItems.Add(save);
      strip.Items.Add(file);
      return strip;
    }

    var first = Strip("first");
    var main = Strip("main");
    form.Controls.Add(first);
    form.Controls.Add(main);
    form.MainMenuStrip = main;
    return (form, first, main, saved);
  }

  [Test]
  public void Given_MainMenuStrip_When_AShortcutTwoStripsShare_Then_TheMainMenuTakesIt() {
    var (form, _, _, saved) = TwoStrips();
    Realize(form);

    var handled = form.ProcessDialogKey(form, new KeyEventArgs(Keys.S, KeyModifiers.Control));

    Assert.Multiple(() => {
      Assert.That(handled, Is.True);
      Assert.That(saved, Is.EqualTo(new[] { "main" }));
    });
  }

  [Test]
  public void Given_MainMenuStrip_When_F10IsPressed_Then_ItsFirstMenuOpens() {
    var (form, first, main, _) = TwoStrips();
    Realize(form);

    var handled = form.ProcessDialogKey(form, new KeyEventArgs(Keys.F10, KeyModifiers.None));

    Assert.Multiple(() => {
      Assert.That(handled, Is.True);
      Assert.That(main.OpenIndex, Is.Zero);
      Assert.That(first.OpenIndex, Is.Negative);
    });
  }

  [Test]
  public void Given_NoMainMenuStrip_When_F10IsPressed_Then_TheFirstStripsMenuOpens() {
    var (form, first, _, _) = TwoStrips();
    form.MainMenuStrip = null;
    Realize(form);

    form.ProcessDialogKey(form, new KeyEventArgs(Keys.F10, KeyModifiers.None));

    Assert.That(first.OpenIndex, Is.Zero);
  }
}
