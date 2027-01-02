using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Native widgets take the application theme's colours when none are set (#122): editors and lists
/// the field colours, captions, buttons and the window the control colours. With the backend's own
/// theme nothing is pushed, so the widgets keep the system's look exactly.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class NativeThemeColorTests {
  private static readonly Color _fieldBack = Color.FromArgb(0xFF, 0x1F, 0x1F, 0x1F);
  private static readonly Color _controlBack = Color.FromArgb(0xFF, 0x2B, 0x2B, 0x2B);
  private static readonly Color _text = Color.FromArgb(0xFF, 0xF0, 0xF0, 0xF0);
  private static readonly Color _explicit = Color.FromArgb(0xFF, 0x80, 0x00, 0x00);

  private static StubTheme Dark() => new() { FieldBackground = _fieldBack, ControlBackground = _controlBack, ControlText = _text };

  [TearDown]
  public void Restore() {
    Application.Theme = null;
    HeadlessBackend.WidgetsWearThemes = false;
  }

  /// <summary>Realizes <paramref name="child"/> on a fresh form and returns the backend.</summary>
  private static HeadlessBackend Realize(Control child, HeadlessBackend? backend = null) {
    backend ??= new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(child);
    Application.Run(form, backend);
    return backend;
  }

  private static T Peer<T>(HeadlessBackend backend) where T : HeadlessPeer => backend.Created.OfType<T>().Single();

  [Test]
  public void Given_an_app_theme_a_text_box_without_colours_gets_the_field_colours() {
    Application.Theme = Dark();

    var peer = Peer<HeadlessTextBoxPeer>(Realize(new TextBox()));

    Assert.Multiple(() => {
      Assert.That(peer.BackColor, Is.EqualTo(_fieldBack));
      Assert.That(peer.ForeColor, Is.EqualTo(_text));
    });
  }

  [Test]
  public void Given_an_app_theme_a_button_has_the_control_colours_from_the_start() {
    Application.Theme = Dark();

    var peer = Peer<HeadlessButtonPeer>(Realize(new Button()));

    Assert.Multiple(() => {
      Assert.That(peer.BackColor, Is.EqualTo(_controlBack));
      Assert.That(peer.ForeColor, Is.EqualTo(_text));
    });
  }

  [Test]
  public void Given_a_widget_that_wears_the_theme_Then_it_gets_only_the_colours_of_the_application() {
    HeadlessBackend.WidgetsWearThemes = true;
    var theme = Dark();
    Application.Theme = theme;
    var box = new TextBox { BackColor = _explicit };

    var peer = Peer<HeadlessTextBoxPeer>(Realize(box));

    Assert.Multiple(() => {
      Assert.That(peer.Theme, Is.SameAs(theme));
      Assert.That(peer.BackColor, Is.EqualTo(_explicit));
      Assert.That(peer.ForeColor, Is.EqualTo(Color.Empty));
    });
  }

  [Test]
  public void Given_a_theme_of_its_own_Then_the_widget_wears_it_until_it_is_taken_away() {
    HeadlessBackend.WidgetsWearThemes = true;
    var theme = Dark();
    var button = new Button { ThemeOverride = theme };
    var peer = Peer<HeadlessButtonPeer>(Realize(button));
    Assert.That(peer.Theme, Is.SameAs(theme));

    button.ThemeOverride = null;
    Assert.That(peer.Theme, Is.Null);
  }

  [Test]
  public void Given_an_app_theme_a_rich_text_box_is_a_field_too() {
    Application.Theme = Dark();

    var peer = Peer<HeadlessRichTextBoxPeer>(Realize(new RichTextBox()));

    Assert.That(peer.BackColor, Is.EqualTo(_fieldBack));
  }

  [Test]
  public void Given_an_app_theme_a_native_list_box_gets_the_field_colours() {
    Application.Theme = Dark();
    var list = new ListBox { Bounds = new(0, 0, 100, 80) };

    var backend = Realize(list, new HeadlessBackend { OfferNativeListBox = true });

    Assert.Multiple(() => {
      Assert.That(list.IsNativeWidget, Is.True, "precondition: promoted");
      Assert.That(backend.LastListBox!.BackColor, Is.EqualTo(_fieldBack));
    });
  }

  [Test]
  public void Given_an_app_theme_a_native_label_gets_the_control_colours() {
    Application.Theme = Dark();
    var label = new Label { Text = "Name" };

    var peer = Peer<HeadlessLabelPeer>(Realize(label));

    Assert.Multiple(() => {
      Assert.That(peer.BackColor, Is.EqualTo(_controlBack));
      Assert.That(peer.ForeColor, Is.EqualTo(_text));
    });
  }

  [Test]
  public void Given_an_app_theme_the_window_gets_the_control_background() {
    Application.Theme = Dark();

    var peer = Peer<HeadlessWindowPeer>(Realize(new TextBox()));

    Assert.That(peer.BackColor, Is.EqualTo(_controlBack));
  }

  [Test]
  public void Given_the_system_theme_no_colour_is_pushed() {
    // Application.Theme stays null: the equivalence class every existing app is in.
    var backend = Realize(new TextBox());

    var editor = Peer<HeadlessTextBoxPeer>(backend);
    var window = Peer<HeadlessWindowPeer>(backend);
    Assert.Multiple(() => {
      Assert.That(editor.BackColor, Is.EqualTo(Color.Empty));
      Assert.That(editor.ForeColor, Is.EqualTo(Color.Empty));
      Assert.That(window.BackColor, Is.EqualTo(Color.Empty));
    });
  }

  [Test]
  public void Given_an_explicit_back_colour_it_wins_over_the_theme() {
    Application.Theme = Dark();

    var peer = Peer<HeadlessTextBoxPeer>(Realize(new TextBox { BackColor = _explicit }));

    Assert.Multiple(() => {
      Assert.That(peer.BackColor, Is.EqualTo(_explicit), "the explicit half wins");
      Assert.That(peer.ForeColor, Is.EqualTo(_text), "the unset half still follows the theme");
    });
  }

  [Test]
  public void Given_an_ambient_back_colour_from_the_parent_it_wins_over_the_theme() {
    Application.Theme = Dark();
    var backend = new HeadlessBackend();
    var form = new Form { BackColor = _explicit };
    form.Controls.Add(new TextBox());
    Application.Run(form, backend);

    Assert.That(Peer<HeadlessTextBoxPeer>(backend).BackColor, Is.EqualTo(_explicit));
  }

  [Test]
  public void Given_an_owner_drawn_control_no_theme_colour_is_pushed_to_its_canvas() {
    Application.Theme = Dark();

    var canvas = Peer<HeadlessCanvasPeer>(Realize(new CheckBox { UseNativeWidget = false }));

    Assert.That(canvas.BackColor, Is.EqualTo(Color.Empty), "the canvas paints the theme itself");
  }

  [Test]
  public void Setting_the_app_theme_at_run_time_re_applies_the_colours() {
    // Given a realized text box under the system theme
    var backend = Realize(new TextBox());
    var peer = Peer<HeadlessTextBoxPeer>(backend);

    // When the application switches to a dark theme
    Application.Theme = Dark();

    // Then the widget takes the field colours
    Assert.That(peer.BackColor, Is.EqualTo(_fieldBack));
  }

  [Test]
  public void Clearing_the_app_theme_hands_the_widgets_back_to_the_system() {
    Application.Theme = Dark();
    var backend = Realize(new TextBox());

    Application.Theme = null;

    var editor = Peer<HeadlessTextBoxPeer>(backend);
    Assert.Multiple(() => {
      Assert.That(editor.BackColor, Is.EqualTo(Color.Empty));
      Assert.That(editor.ForeColor, Is.EqualTo(Color.Empty));
      Assert.That(Peer<HeadlessWindowPeer>(backend).BackColor, Is.EqualTo(Color.Empty));
    });
  }

  [Test]
  public void A_closed_form_no_longer_follows_the_app_theme() {
    var backend = new HeadlessBackend { ModalAction = static window => window.Close() };
    var form = new Form();
    form.Controls.Add(new TextBox());
    form.ShowDialog(null, backend);
    var peer = Peer<HeadlessTextBoxPeer>(backend);

    Application.Theme = Dark();

    Assert.That(peer.BackColor, Is.EqualTo(Color.Empty));
  }
}
