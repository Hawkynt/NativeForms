using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Controls hosted in a drop-down (#1037): a <see cref="ToolStripControlHost"/> in a <see cref="ToolStripDropDown"/> or
/// <see cref="ContextMenuStrip"/> shows its control in the popup, live, in a row as large as the control.
/// </summary>
[TestFixture]
internal sealed class DropDownHostedControlTests {
  private Form _form = null!;
  private TextBox _editor = null!;
  private HeadlessBackend _backend = null!;

  [SetUp]
  public void ShowForm() {
    _editor = new() { Bounds = new(10, 10, 200, 24) };
    _form = new();
    _form.Controls.Add(_editor);
    _backend = new();
    Application.Run(_form, _backend);
  }

  [TearDown]
  public void CloseForm() => _form.Close();

  private HeadlessPopupPeer Popup(int index = 0) => _backend.Created.OfType<HeadlessPopupPeer>().ElementAt(index);

  private static HeadlessPeer PeerOf(Control control) => (HeadlessPeer)control.Peer!;

  private static ToolStripDropDown DropDown(params Control[] controls) {
    var dropDown = new ToolStripDropDown();
    foreach (var control in controls)
      dropDown.Items.Add(new ToolStripControlHost(control));

    return dropDown;
  }

  private static IEnumerable<TestCaseData> Kinds() {
    yield return new TestCaseData((Func<Control>)(() => new TextBox())).SetArgDisplayNames("text box");
    yield return new TestCaseData((Func<Control>)(() => new ComboBox())).SetArgDisplayNames("combo box");
    yield return new TestCaseData((Func<Control>)(() => new ListBox())).SetArgDisplayNames("list");
    yield return new TestCaseData((Func<Control>)(() => new TreeView())).SetArgDisplayNames("tree");
    yield return new TestCaseData((Func<Control>)(() => new MonthCalendar())).SetArgDisplayNames("owner-drawn control");
  }

  [TestCaseSource(nameof(Kinds))]
  public void A_hosted_control_shows_inside_the_popup(Func<Control> create) {
    var control = create();
    control.Size = new(150, 90);
    var dropDown = DropDown(control);

    dropDown.Show(_editor, 0, 24);

    var popup = this.Popup();
    Assert.Multiple(() => {
      Assert.That(dropDown.IsOpen, Is.True);
      Assert.That(popup.HostsControls, Is.True, "set before the popup shows");
      Assert.That(popup.Children, Is.EqualTo(new[] { control.Peer }));
      Assert.That(PeerOf(control).Visible, Is.True);
      Assert.That(PeerOf(control).Bounds, Is.EqualTo(new Rectangle(new(1, 1), control.Size)));
      Assert.That(popup.ShowCalls.Single().Size, Is.EqualTo(control.Size + new Size(2, 2)), "the border is all that is added");
    });
  }

  [Test]
  public void Sent_keys_go_to_the_hosted_control_with_the_focus() {
    var box = new TextBox { Size = new(100, 24) };
    var editor = new TextBox();
    var form = new Form { Controls = { editor } };
    var other = new Form { Controls = { new TextBox() } };
    form.Load += (_, _) => other.Show(); // opened last, so what keys go to while no form has a focused control
    Application.Run(form, new HeadlessBackend());
    try {
      DropDown(box, new ListBox()).Show(editor, 0, 24);
      box.Focus();

      Assert.That(SendKeys.TargetForm(), Is.SameAs(form), "the drop-down belongs to it");
      SendKeys.DeliverToFocus(SendKeys.Parse("x{TAB}"));

      Assert.Multiple(() => {
        Assert.That(box.Text, Is.EqualTo("x"));
        Assert.That(box.Focused, Is.False, "Tab went on to the list");
      });
    } finally {
      other.Close();
      form.Close();
    }
  }

  [Test]
  public void A_panel_shows_with_its_children() {
    var button = new Button { Bounds = new(5, 5, 60, 20) };
    var panel = new Panel { Size = new(120, 60) };
    panel.Controls.Add(button);

    DropDown(panel).Show(_editor, 0, 24);

    Assert.Multiple(() => {
      Assert.That(((HeadlessCanvasPeer)panel.Peer!).Children, Is.EqualTo(new[] { button.Peer }));
      Assert.That(PeerOf(button).Visible, Is.True);
      Assert.That(button.PointToScreen(Point.Empty), Is.Not.Null);
    });
  }

  [Test]
  public void A_menu_mixes_rows_and_hosted_controls() {
    var box = new TextBox { Size = new(100, 30) };
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Copy"));
    menu.Items.Add(new ToolStripControlHost(box));
    menu.Items.Add(new ToolStripMenuItem("Paste"));
    var pasted = 0;
    menu.Items[2].Click += (_, _) => ++pasted;

    menu.Show(_editor, 0, 0);
    var popup = this.Popup();
    var row = _backend.Theme.RowHeight;
    var graphics = popup.RaisePaint();
    popup.RaiseMouseDown(40, 1 + row + 30 + (row / 2));

    Assert.Multiple(() => {
      Assert.That(popup.ShowCalls.Single().Size.Height, Is.EqualTo(2 + (2 * row) + 30));
      Assert.That(box.Location, Is.EqualTo(new Point(1 + MenuDropDown.IconColumnWidth, 1 + row)), "past the image margin");
      Assert.That(graphics.Operations, Has.Some.Contains("Copy").And.Some.Contains("Paste"));
      Assert.That(pasted, Is.EqualTo(1));
      Assert.That(menu.IsOpen, Is.False);
    });
  }

  [Test]
  public void A_menu_without_hosted_controls_has_no_surface() {
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Copy"));

    menu.Show(_editor, 0, 0);

    Assert.That(this.Popup().HostsControls, Is.False);
  }

  [Test]
  public void A_submenu_hosts_controls() {
    var box = new TextBox { Size = new(100, 30) };
    var menu = new ContextMenuStrip();
    var parent = new ToolStripMenuItem("Find");
    parent.DropDownItems.Add(new ToolStripControlHost(box));
    menu.Items.Add(parent);

    menu.Show(_editor, 0, 0);
    this.Popup().RaiseMouseMove(40, 10);

    Assert.Multiple(() => {
      Assert.That(this.Popup(0).HostsControls, Is.False);
      Assert.That(this.Popup(1).Children, Is.EqualTo(new[] { box.Peer }));
      Assert.That(this.Popup(1).ParentPopup, Is.SameAs(this.Popup(0)));
    });
  }

  // --- Size ---------------------------------------------------------------------------------------

  [Test]
  public void Margin_and_padding_surround_the_control() {
    var box = new Panel { Size = new(100, 40) };
    var dropDown = new ToolStripDropDown();
    dropDown.Items.Add(new ToolStripControlHost(box) { Margin = new(1, 2, 3, 4), Padding = new(5) });

    dropDown.Show(_editor, 0, 0);

    Assert.Multiple(() => {
      Assert.That(this.Popup().ShowCalls.Single().Size, Is.EqualTo(new Size(2 + 100 + 4 + 10, 2 + 40 + 6 + 10)));
      Assert.That(box.Bounds, Is.EqualTo(new Rectangle(1 + 1 + 5, 1 + 2 + 5, 100, 40)));
    });
  }

  [Test]
  public void An_item_without_AutoSize_takes_its_own_size() {
    var box = new Panel { Size = new(100, 40) };
    var dropDown = new ToolStripDropDown();
    dropDown.Items.Add(new ToolStripControlHost(box) { AutoSize = false, Size = new(180, 70) });

    dropDown.Show(_editor, 0, 0);

    Assert.Multiple(() => {
      Assert.That(this.Popup().ShowCalls.Single().Size, Is.EqualTo(new Size(182, 72)));
      Assert.That(box.Size, Is.EqualTo(new Size(180, 70)));
    });
  }

  [Test]
  public void A_hosted_control_that_grows_or_shrinks_takes_the_popup_along() {
    var box = new Panel { Size = new(100, 40) };
    var dropDown = DropDown(box);
    dropDown.Show(_editor, 0, 0);

    box.Size = new(160, 90);
    var grown = this.Popup().ResizeCalls[^1];
    box.Size = new(60, 20);

    Assert.Multiple(() => {
      Assert.That(grown, Is.EqualTo(new Size(162, 92)));
      Assert.That(this.Popup().ResizeCalls[^1], Is.EqualTo(new Size(62, 22)));
      Assert.That(box.Bounds, Is.EqualTo(new Rectangle(1, 1, 60, 20)));
    });
  }

  [Test]
  public void A_control_stretched_to_its_row_keeps_the_size_it_asked_for() {
    var narrow = new Panel { Size = new(50, 20) };
    var wide = new Panel { Size = new(150, 20) };
    var dropDown = DropDown(narrow, wide);
    dropDown.Show(_editor, 0, 0);
    var stretched = narrow.Width;

    wide.Width = 80;

    Assert.Multiple(() => {
      Assert.That(stretched, Is.EqualTo(150));
      Assert.That(narrow.Width, Is.EqualTo(80));
      Assert.That(this.Popup().ResizeCalls[^1], Is.EqualTo(new Size(82, 42)));
    });
  }

  [Test]
  public void An_item_that_is_not_available_hides_its_control() {
    var box = new Panel { Size = new(100, 40) };
    var dropDown = DropDown(box, new Panel { Size = new(100, 10) });
    dropDown.Items[0].Available = false;

    dropDown.Show(_editor, 0, 0);

    Assert.Multiple(() => {
      Assert.That(PeerOf(box).Visible, Is.False);
      Assert.That(this.Popup().ShowCalls.Single().Size.Height, Is.EqualTo(12));
    });
  }

  // --- Keyboard and focus --------------------------------------------------------------------------

  [Test]
  public void Opening_leaves_the_focus_in_the_owner() {
    _editor.Focus();
    var box = new TextBox();
    var dropDown = DropDown(box);
    dropDown.AutoClose = false;

    dropDown.Show(_editor, 0, 24);

    Assert.Multiple(() => {
      Assert.That(_editor.Focused, Is.True);
      Assert.That(box.Focused, Is.False);
      Assert.That(this.Popup().LightDismiss, Is.False);
    });
  }

  [Test]
  public void The_drop_down_is_focused_when_the_focus_goes_to_a_control_in_it() {
    _editor.Focus();
    var list = new ListBox { Size = new(80, 60) };
    var dropDown = DropDown(list);
    dropDown.AutoClose = false;
    var asked = new List<bool>();
    _editor.LostFocus += (_, _) => asked.Add(dropDown.Focused); // a completion list closes itself on false
    dropDown.Show(_editor, 0, 24);
    var before = dropDown.Focused;

    list.Focus();
    var inside = dropDown.Focused;
    _editor.Focus();

    Assert.Multiple(() => {
      Assert.That(before, Is.False);
      Assert.That(asked, Is.EqualTo(new[] { true }));
      Assert.That(inside, Is.True);
      Assert.That(dropDown.Focused, Is.False, "back in the editor");
    });
  }

  [Test]
  public void The_keyboard_in_the_drop_down_neither_validates_nor_changes_the_forms_active_control() {
    _editor.Focus();
    var validating = 0;
    _editor.Validating += (_, _) => ++validating;
    var box = new TextBox();
    var panel = new Panel { Size = new(80, 40) };
    panel.Controls.Add(box);
    DropDown(panel).Show(_editor, 0, 24);

    box.Focus();

    Assert.Multiple(() => {
      Assert.That(box.Focused, Is.True);
      Assert.That(box.CanFocus, Is.True);
      Assert.That(panel.ContainsFocus, Is.True);
      Assert.That(box.FindForm(), Is.Null);
      Assert.That(_form.ActiveControl, Is.SameAs(_editor));
      Assert.That(validating, Is.Zero);
    });
  }

  [Test]
  public void Typing_reaches_the_hosted_text_box() {
    var box = new TextBox();
    DropDown(box).Show(_editor, 0, 24);
    box.Focus();

    ((HeadlessTextBoxPeer)box.Peer!).SimulateKeystroke(Keys.A, 'a');

    Assert.That(box.Text, Is.EqualTo("a"));
  }

  [Test]
  public void Tab_walks_the_hosted_controls_and_wraps() {
    var first = new TextBox();
    var inner = new TextBox();
    var panel = new Panel { Size = new(100, 40) };
    panel.Controls.Add(inner);
    var last = new TextBox();
    DropDown(first, panel, last).Show(_editor, 0, 24);
    first.Focus();
    var order = new List<Control>();
    foreach (var box in new[] { first, inner, last })
      box.GotFocus += (sender, _) => order.Add((Control)sender!);

    ((HeadlessTextBoxPeer)first.Peer!).SimulateKeyDown(Keys.Tab);
    ((HeadlessTextBoxPeer)inner.Peer!).SimulateKeyDown(Keys.Tab);
    ((HeadlessTextBoxPeer)last.Peer!).SimulateKeyDown(Keys.Tab);
    ((HeadlessTextBoxPeer)first.Peer!).SimulateKeyDown(Keys.Tab, KeyModifiers.Shift);

    Assert.That(order, Is.EqualTo(new Control[] { inner, last, first, last }));
  }

  [Test]
  public void The_padding_of_the_drop_down_goes_around_the_hosted_controls() {
    var list = new ListBox { Size = new(100, 60) };
    var dropDown = DropDown(list);
    dropDown.Padding = new(3, 4, 5, 6);

    dropDown.Show(_editor, 0, 24);
    var padded = (this.Popup().ShowCalls.Single().Size, PeerOf(list).Bounds);
    dropDown.Padding = Padding.Empty;

    Assert.Multiple(() => {
      Assert.That(padded, Is.EqualTo((new Size(110, 72), new Rectangle(4, 5, 100, 60))));
      Assert.That(dropDown.Size, Is.EqualTo(new Size(102, 62)), "set while it is open");
      Assert.That(PeerOf(list).Bounds, Is.EqualTo(new Rectangle(1, 1, 100, 60)));
    });
  }

  [Test]
  public void A_drop_down_of_a_set_size_keeps_it_and_the_hosted_controls_theirs() {
    var list = new ListBox { Size = new(100, 60) };
    var dropDown = DropDown(list);
    dropDown.AutoSize = false;
    dropDown.Size = new(200, 150);

    dropDown.Show(_editor, 0, 24);
    var opened = this.Popup().ShowCalls.Single().Size;
    dropDown.Size = new(180, 90); // what a resize grip on the drop-down does

    Assert.Multiple(() => {
      Assert.That(opened, Is.EqualTo(new Size(200, 150)));
      Assert.That(this.Popup().ResizeCalls[^1], Is.EqualTo(new Size(180, 90)));
      Assert.That(PeerOf(list).Bounds.Size, Is.EqualTo(list.Size).And.EqualTo(new Size(100, 60)));
    });
  }

  [Test]
  public void The_minimum_size_of_the_drop_down_widens_its_menu_rows() {
    var menu = new ContextMenuStrip { MinimumSize = new(400, 0) };
    menu.Items.Add(new ToolStripMenuItem("Copy"));
    menu.Items.Add(new ToolStripControlHost(new TextBox { Size = new(100, 24) }));

    menu.Show(_editor, 0, 24);
    var clicked = 0;
    menu.Items[0].Click += (_, _) => ++clicked;
    this.Popup().RaiseMouseDown(390, 5);

    Assert.Multiple(() => {
      Assert.That(this.Popup().ShowCalls.Single().Size.Width, Is.EqualTo(400));
      Assert.That(clicked, Is.EqualTo(1));
    });
  }

  private sealed class KeyedDropDown : ToolStripDropDown {
    public List<Keys> Seen { get; } = [];

    protected internal override bool ProcessDialogKey(Keys keyData) {
      this.Seen.Add(keyData);
      return keyData == Keys.F4 || base.ProcessDialogKey(keyData);
    }
  }

  [Test]
  public void A_drop_down_of_ones_own_gets_the_dialog_keys_of_its_controls_and_rows() {
    var box = new TextBox();
    var dropDown = new KeyedDropDown();
    dropDown.Items.Add(new ToolStripControlHost(box));
    dropDown.Show(_editor, 0, 24);

    this.Popup().RaiseKeyDown(Keys.F5); // while the form has the focus
    box.Focus();
    var peer = (HeadlessTextBoxPeer)box.Peer!;
    var kept = peer.SimulateKeyDown(Keys.F4);
    var passed = peer.SimulateKeyDown(Keys.F6);
    peer.SimulateKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That((kept, passed), Is.EqualTo((true, false)));
      Assert.That(dropDown.Seen, Is.EqualTo(new[] { Keys.F5, Keys.F4, Keys.F6, Keys.Escape }));
      Assert.That(dropDown.IsOpen, Is.False, "the base leaves Escape to close it");
    });
  }

  [Test]
  public void Tab_with_nowhere_to_go_ends() {
    var label = new Label();
    var box = new TextBox();
    var dropDown = DropDown(label, box);
    dropDown.Show(_editor, 0, 24);
    box.Focus();

    Assert.Multiple(() => {
      Assert.That(((HeadlessTextBoxPeer)box.Peer!).SimulateKeyDown(Keys.Tab), Is.True);
      Assert.That(box.Focused, Is.True);
      Assert.That(label.Parent!.SelectNextControl(null, forward: true, tabStopOnly: true, nested: true, wrap: true), Is.True);
      box.Enabled = false;
      Assert.That(label.Parent!.SelectNextControl(box, forward: true, tabStopOnly: true, nested: true, wrap: true), Is.False);
    });
  }

  [Test]
  public void The_down_arrow_onto_a_hosted_control_hands_it_the_keyboard() {
    var box = new TextBox();
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Copy"));
    menu.Items.Add(new ToolStripControlHost(box));
    menu.Show(_editor, 0, 0);

    this.Popup().RaiseKeyDown(Keys.Down);
    var onFirst = box.Focused;
    this.Popup().RaiseKeyDown(Keys.Down);

    Assert.That((onFirst, box.Focused), Is.EqualTo((false, true)));
  }

  [TestCase(true)]
  [TestCase(false)]
  public void Escape_in_a_hosted_control_closes_as_AutoClose_says(bool autoClose) {
    var box = new TextBox();
    var dropDown = DropDown(box);
    dropDown.AutoClose = autoClose;
    ToolStripDropDownCloseReason? reason = null;
    dropDown.Closed += (_, e) => reason = e.CloseReason;
    dropDown.Show(_editor, 0, 24);
    box.Focus();

    var taken = ((HeadlessTextBoxPeer)box.Peer!).SimulateKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(dropDown.IsOpen, Is.EqualTo(!autoClose));
      Assert.That(taken, Is.EqualTo(autoClose), "a drop-down that stays leaves the key to the control");
      Assert.That(reason, Is.EqualTo(autoClose ? ToolStripDropDownCloseReason.Keyboard : null));
    });
  }

  [Test]
  public void A_popup_of_a_hosted_control_belongs_to_the_form() {
    var combo = new ComboBox { Size = new(100, 24) };
    combo.Items.Add("one");
    DropDown(combo).Show(_editor, 0, 24);

    ((HeadlessCanvasPeer)combo.Peer!).RaiseMouseDown(95, 10);

    Assert.That(this.Popup(1).OwnerWindow, Is.SameAs(_form.Peer));
  }

  // --- Life cycle -----------------------------------------------------------------------------------

  [Test]
  public void Closing_takes_the_peers_down_and_keeps_the_control_for_the_next_opening() {
    var box = new TextBox { Text = "kept" };
    var dropDown = DropDown(box);
    dropDown.Show(_editor, 0, 24);
    var parent = box.Parent;
    dropDown.Close();
    var closed = (box.Peer, box.Visible);

    dropDown.Show(_editor, 0, 24);

    Assert.Multiple(() => {
      Assert.That(closed, Is.EqualTo(((object?)null, false)));
      Assert.That(this.Popup(1).Children, Is.EqualTo(new[] { box.Peer }));
      Assert.That(PeerOf(box).Text, Is.EqualTo("kept"));
      Assert.That(box.Parent, Is.SameAs(parent));
    });
  }

  [Test]
  public void A_control_moves_out_of_the_form_it_was_on() {
    var box = new TextBox();
    _form.Controls.Add(box);

    DropDown(box).Show(_editor, 0, 24);

    Assert.Multiple(() => {
      Assert.That(_form.Controls, Does.Not.Contain(box));
      Assert.That(this.Popup().Children, Is.EqualTo(new[] { box.Peer }));
    });
  }

  [Test]
  public void A_subclass_that_builds_its_items_runs() {
    var popup = new CompletionPopup();
    string? picked = null;
    popup.Picked += text => picked = text;
    _editor.Focus();

    popup.Show(_editor, new Point(0, 24));
    popup.List.Items.AddRange(["alpha", "beta"]);
    popup.Pick(1);

    Assert.That((picked, popup.IsOpen, _editor.Focused), Is.EqualTo(("beta", false, true)));
  }

  private sealed class CompletionPopup : ToolStripDropDown {
    public ListBox List { get; } = new() { Size = new(120, 80) };
    public event Action<string>? Picked;

    public CompletionPopup() {
      this.AutoClose = false;
      this.Items.Add(new ToolStripControlHost(this.List) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = this.List.Size });
    }

    public void Pick(int index) {
      this.List.SelectedIndex = index;
      this.Picked?.Invoke((string)this.List.SelectedItem!);
      this.Close();
    }
  }
}
