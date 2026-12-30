using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Form.TopLevel"/>: a form that is no top-level window goes into another control like a panel — the
/// document pane of a docking layout, a wizard page.
/// </summary>
[TestFixture]
internal sealed class FormTopLevelTests {
  private static (Form Outer, Panel Host, Form Inner, HeadlessBackend Backend) Hosted(bool visible = true) {
    var inner = new Form { TopLevel = false, FormBorderStyle = FormBorderStyle.None, Bounds = new(5, 6, 120, 80), Visible = visible };
    inner.Controls.Add(new Button { Text = "OK" });
    var host = new Panel { Bounds = new(0, 0, 300, 200) };
    host.Controls.Add(inner);
    var outer = new Form { Size = new(400, 300) };
    outer.Controls.Add(host);
    var backend = new HeadlessBackend();
    return (outer, host, inner, backend);
  }

  [Test]
  public void A_form_is_top_level_by_default_and_reports_itself_as_its_top_level_control() {
    var form = new Form();

    Assert.Multiple(() => {
      Assert.That(form.TopLevel, Is.True);
      Assert.That(form.TopLevelControl, Is.SameAs(form));
    });
  }

  [Test]
  public void A_hosted_form_realizes_onto_a_canvas_in_its_parent_and_no_window() {
    var (outer, host, inner, backend) = Hosted();

    Application.Run(outer, backend);

    Assert.Multiple(() => {
      Assert.That(backend.Created.OfType<HeadlessWindowPeer>().Count(), Is.EqualTo(1), "the outer form's window only");
      Assert.That(inner.Peer, Is.InstanceOf<HeadlessCanvasPeer>());
      Assert.That(inner.IsHandleCreated, Is.True);
      Assert.That(inner.Controls[0].IsHandleCreated, Is.True, "its controls realize inside it");
      Assert.That(inner.TopLevelControl, Is.SameAs(outer));
      Assert.That(inner.Controls[0].TopLevelControl, Is.SameAs(outer));
      Assert.That(inner.Controls[0].FindForm(), Is.SameAs(inner));
    });
  }

  [Test]
  public void A_hosted_form_paints_its_back_colour() {
    var (outer, _, inner, backend) = Hosted();
    inner.BackColor = Color.Teal;
    Application.Run(outer, backend);
    var graphics = new RecordingGraphics();

    ((HeadlessCanvasPeer)inner.Peer!).RaisePaint(graphics);

    Assert.That(graphics.Operations, Has.Some.EqualTo("fill #FF008080 0,0,120,80"));
  }

  [Test]
  public void A_hosted_form_loads_once_when_it_is_first_shown_realized() {
    var (outer, _, inner, backend) = Hosted(visible: false);
    var loads = 0;
    inner.Load += (_, _) => ++loads;
    Application.Run(outer, backend);
    Assert.That(loads, Is.Zero, "hidden");

    inner.Show();
    inner.Hide();
    inner.Show();

    Assert.Multiple(() => {
      Assert.That(inner.Visible, Is.True);
      Assert.That(loads, Is.EqualTo(1));
    });
  }

  [Test]
  public void Closing_a_hosted_form_asks_first_then_takes_it_out_of_its_parent() {
    var (outer, host, inner, backend) = Hosted();
    Application.Run(outer, backend);
    var events = new List<string>();
    var veto = true;
    inner.FormClosing += (_, e) => { events.Add("closing"); e.Cancel = veto; };
    inner.FormClosed += (_, _) => events.Add("closed");

    inner.Close();
    Assert.That(host.Controls.Contains(inner), Is.True, "vetoed");

    veto = false;
    inner.Close();

    Assert.Multiple(() => {
      Assert.That(host.Controls.Contains(inner), Is.False);
      Assert.That(events, Is.EqualTo(new[] { "closing", "closing", "closed" }));
    });
  }

  [Test]
  public void A_form_in_another_control_cannot_turn_top_level() {
    var (_, _, inner, _) = Hosted();

    Assert.Throws<ArgumentException>(() => inner.TopLevel = true);
  }

  [Test]
  public void A_hosted_form_taken_out_of_its_parent_can_turn_top_level_again() {
    var (_, host, inner, _) = Hosted();
    host.Controls.Remove(inner);

    inner.TopLevel = true;

    Assert.That(inner.TopLevel, Is.True);
  }

  [Test]
  public void An_mdi_child_is_not_top_level() {
    var parent = new Form { IsMdiContainer = true };
    var child = new Form { MdiParent = parent };

    Assert.Multiple(() => {
      Assert.That(child.TopLevel, Is.False);
      Assert.That(child.TopLevelControl, Is.SameAs(parent));
    });
  }

  [Test]
  public void A_popup_of_a_control_in_a_hosted_form_belongs_to_the_outer_window() {
    var (outer, _, inner, backend) = Hosted();
    Application.Run(outer, backend);

    Assert.That(inner.Controls[0].OwnerWindowPeer, Is.SameAs(outer.WindowPeer));
  }

  [Test]
  public void Only_a_form_turns_top_level_through_SetTopLevel() {
    var probe = new TopLevelProbe();

    Assert.Multiple(() => {
      Assert.That(probe.IsTopLevel, Is.False);
      Assert.Throws<NotSupportedException>(() => probe.MakeTopLevel(true));
      Assert.DoesNotThrow(() => probe.MakeTopLevel(false));
    });
  }

  private sealed class TopLevelProbe : Panel {
    public bool IsTopLevel => this.GetTopLevel();

    public void MakeTopLevel(bool value) => this.SetTopLevel(value);
  }
}
