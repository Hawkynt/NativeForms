using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #148: a backend handed an <see cref="IWindowPeer"/> owner (a message box, a common dialog) can map
/// it back to the <see cref="Form"/> it belongs to without reflection.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class FormWindowPeerTests {
  [Test]
  public void An_unshown_form_has_no_window_peer()
      => Assert.That(new Form().WindowPeer, Is.Null);

  [Test]
  public void A_shown_forms_peer_maps_back_to_the_form() {
    var backend = new HeadlessBackend();
    var main = new Form();
    var tool = new Form();
    Form? foundMain = null, foundTool = null;
    backend.RunAction = () => {
      tool.Show();
      foundMain = Form.FromWindowPeer(main.WindowPeer);
      foundTool = Form.FromWindowPeer(tool.WindowPeer);
      tool.Close();
    };

    Application.Run(main, backend);

    Assert.Multiple(() => {
      Assert.That(foundMain, Is.SameAs(main));
      Assert.That(foundTool, Is.SameAs(tool));
    });
  }

  [Test]
  public void Null_and_a_foreign_peer_map_to_nothing() {
    var backend = new HeadlessBackend();
    var main = new Form();
    Form? fromNull = main, fromForeign = main;
    backend.RunAction = () => {
      fromNull = Form.FromWindowPeer(null);
      fromForeign = Form.FromWindowPeer((IWindowPeer)backend.CreateWindow());
    };

    Application.Run(main, backend);

    Assert.Multiple(() => {
      Assert.That(fromNull, Is.Null);
      Assert.That(fromForeign, Is.Null);
    });
  }

  [Test]
  public void A_closed_forms_old_peer_maps_to_nothing() {
    var backend = new HeadlessBackend();
    var main = new Form();
    var tool = new Form();
    IWindowPeer? oldPeer = null;
    Form? afterClose = main;
    backend.RunAction = () => {
      tool.Show();
      oldPeer = tool.WindowPeer;
      tool.Close();
      afterClose = Form.FromWindowPeer(oldPeer);
    };

    Application.Run(main, backend);

    Assert.Multiple(() => {
      Assert.That(oldPeer, Is.Not.Null);
      Assert.That(afterClose, Is.Null);
    });
  }
}
