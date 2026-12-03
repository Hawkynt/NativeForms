using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="TextBox.BorderStyle"/>: an application composite that draws its own field shell can host
/// a borderless editor, the same way the toolkit's own composites do.
/// </summary>
[TestFixture]
internal sealed class TextBoxBorderStyleTests {
  private static HeadlessTextBoxPeer Realize(TextBox box) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessTextBoxPeer>().Single();
  }

  [Test]
  public void By_default_a_text_box_is_framed_and_the_peer_is_left_alone() {
    var box = new TextBox();

    var peer = Realize(box);

    Assert.Multiple(() => {
      Assert.That(box.BorderStyle, Is.EqualTo(BorderStyle.Fixed3D));
      Assert.That(peer.HasFrame, Is.True);
      Assert.That(peer.Calls, Has.None.StartsWith("hasFrame"), "the native default is untouched");
    });
  }

  [Test]
  public void Given_no_border_before_realization_then_the_editor_is_realized_without_a_frame() {
    var peer = Realize(new TextBox { BorderStyle = BorderStyle.None });

    Assert.That(peer.HasFrame, Is.False);
  }

  [Test]
  public void A_single_line_border_is_framed() {
    var peer = Realize(new TextBox { BorderStyle = BorderStyle.FixedSingle });

    Assert.That(peer.HasFrame, Is.True);
  }

  [Test]
  public void Changing_the_border_of_a_realized_box_forwards_it_immediately() {
    var box = new TextBox();
    var peer = Realize(box);

    box.BorderStyle = BorderStyle.None;
    var afterNone = peer.HasFrame;
    box.BorderStyle = BorderStyle.Fixed3D;

    Assert.Multiple(() => {
      Assert.That(afterNone, Is.False);
      Assert.That(peer.HasFrame, Is.True);
    });
  }

  [Test]
  public void Setting_the_same_border_again_is_no_peer_call() {
    var box = new TextBox();
    var peer = Realize(box);

    box.BorderStyle = BorderStyle.Fixed3D;
    box.BorderStyle = BorderStyle.FixedSingle; // still framed: nothing to tell the editor

    Assert.That(peer.Calls, Has.None.StartsWith("hasFrame"));
  }

  [Test]
  public void An_undefined_border_style_is_rejected()
      => Assert.Throws<ArgumentOutOfRangeException>(() => new TextBox { BorderStyle = (BorderStyle)42 });

  [Test]
  public void The_toolkits_own_composites_host_borderless_editors() {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(new SearchBox { Bounds = new(0, 0, 150, 24) });
    form.Controls.Add(new TokenBox { Bounds = new(0, 30, 150, 24) });
    Application.Run(form, backend);

    Assert.That(backend.Created.OfType<HeadlessTextBoxPeer>().Select(p => p.HasFrame), Is.All.False);
  }
}
