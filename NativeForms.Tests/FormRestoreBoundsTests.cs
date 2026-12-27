using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Form.RestoreBounds"/>: the bounds the form has, or returns to from minimized or maximized,
/// as Windows Forms reports them — what an application saves to reopen its window where the user left it.
/// </summary>
[TestFixture]
internal sealed class FormRestoreBoundsTests {
  private static HeadlessWindowPeer Realize(Form form) {
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessWindowPeer>().Single();
  }

  [Test]
  public void A_normal_form_reports_its_bounds() {
    var form = new Form { Bounds = new(30, 40, 300, 200) };
    Assert.That(form.RestoreBounds, Is.EqualTo(new Rectangle(30, 40, 300, 200)));

    var peer = Realize(form);
    peer.FireBoundsChanged(new(50, 60, 320, 210));

    Assert.That(form.RestoreBounds, Is.EqualTo(new Rectangle(50, 60, 320, 210)));
  }

  [Test]
  public void A_form_the_user_maximizes_keeps_the_bounds_it_had() {
    var form = new Form { Bounds = new(30, 40, 300, 200) };
    var peer = Realize(form);

    peer.FireWindowStateChanged(FormWindowState.Maximized);
    peer.FireBoundsChanged(new(0, 0, 1024, 740));

    Assert.Multiple(() => {
      Assert.That(form.Bounds, Is.EqualTo(new Rectangle(0, 0, 1024, 740)));
      Assert.That(form.RestoreBounds, Is.EqualTo(new Rectangle(30, 40, 300, 200)));
    });
  }

  [Test]
  public void Minimizing_a_maximized_form_keeps_the_bounds_from_before_the_maximize() {
    var form = new Form { Bounds = new(30, 40, 300, 200) };
    var peer = Realize(form);

    peer.FireWindowStateChanged(FormWindowState.Maximized);
    peer.FireBoundsChanged(new(0, 0, 1024, 740));
    peer.FireWindowStateChanged(FormWindowState.Minimized);

    Assert.That(form.RestoreBounds, Is.EqualTo(new Rectangle(30, 40, 300, 200)));
  }

  [Test]
  public void Restoring_reports_the_bounds_again() {
    var form = new Form { Bounds = new(30, 40, 300, 200) };
    var peer = Realize(form);
    peer.FireWindowStateChanged(FormWindowState.Maximized);
    peer.FireBoundsChanged(new(0, 0, 1024, 740));

    peer.FireWindowStateChanged(FormWindowState.Normal);
    peer.FireBoundsChanged(new(30, 40, 300, 200));

    Assert.That(form.RestoreBounds, Is.EqualTo(form.Bounds));
  }

  [Test]
  public void A_form_maximized_in_code_keeps_the_bounds_it_had() {
    var form = new Form { Bounds = new(30, 40, 300, 200) };
    var peer = Realize(form);

    form.WindowState = FormWindowState.Maximized;
    peer.FireBoundsChanged(new(0, 0, 1024, 740));

    Assert.That(form.RestoreBounds, Is.EqualTo(new Rectangle(30, 40, 300, 200)));
  }

  [Test]
  public void Bounds_set_while_maximized_become_the_restore_bounds() {
    var form = new Form { WindowState = FormWindowState.Maximized };
    form.Bounds = new(30, 40, 300, 200);

    Assert.That(form.RestoreBounds, Is.EqualTo(new Rectangle(30, 40, 300, 200)));
  }

  [Test]
  public void A_maximized_mdi_child_reports_the_bounds_it_returns_to() {
    var parent = new Form { IsMdiContainer = true, Size = new(800, 600) };
    var child = new Form { MdiParent = parent, Bounds = new(10, 20, 200, 150) };
    Realize(parent);
    child.Show();
    var normal = child.Bounds;

    child.WindowState = FormWindowState.Maximized;

    Assert.Multiple(() => {
      Assert.That(child.Bounds, Is.Not.EqualTo(normal));
      Assert.That(child.RestoreBounds, Is.EqualTo(normal));
    });
  }
}
