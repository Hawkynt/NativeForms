using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Owners given as an <see cref="IWin32Window"/>, as Windows Forms takes them: a control stands for its top-level
/// form, any other window for the open form with its handle.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32WindowOwnerTests {
  private sealed class HandleWrapper(nint handle) : IWin32Window {
    public nint Handle => handle;
  }

  private static (HeadlessBackend Backend, Form Main, Button Button) Running(Action<HeadlessBackend, Form, Button> during) {
    var backend = new HeadlessBackend();
    var main = new Form();
    var panel = new Panel();
    var button = new Button();
    panel.Controls.Add(button);
    main.Controls.Add(panel);
    backend.RunAction = () => {
      during(backend, main, button);
      main.Close();
    };
    Application.Run(main, backend);
    return (backend, main, button);
  }

  [Test]
  public void Given_a_control_on_a_form_When_a_dialog_is_shown_with_it_as_owner_Then_its_form_owns_the_dialog() {
    IWindowPeer? owner = null;
    IWindowPeer? mainPeer = null;
    Running((backend, main, button) => {
      mainPeer = main.WindowPeer;
      backend.ModalAction = peer => {
        owner = peer.ModalOwner;
        peer.Close();
      };
      new Form().ShowDialog(button);
    });

    Assert.That(owner, Is.SameAs(mainPeer));
  }

  [Test]
  public void Given_a_handle_wrapper_When_a_message_box_is_shown_with_it_as_owner_Then_the_form_with_that_handle_owns_it() {
    IWindowPeer? mainPeer = null;
    var (backend, _, _) = Running((_, main, _) => {
      mainPeer = main.WindowPeer;
      Assert.That(main.Handle, Is.Not.Zero);
      MessageBox.Show(new HandleWrapper(main.Handle), "text", "caption");
    });

    Assert.That(backend.MessageBoxes.Single().Owner, Is.Not.Null.And.SameAs(mainPeer));
  }

  [Test]
  public void Given_a_control_When_a_message_box_is_shown_with_it_as_owner_Then_its_form_owns_it() {
    IWindowPeer? mainPeer = null;
    var (backend, _, _) = Running((_, main, button) => {
      mainPeer = main.WindowPeer;
      MessageBox.Show(button, "text", "caption", MessageBoxButtons.OK, MessageBoxIcon.Information);
    });

    Assert.That(backend.MessageBoxes.Single().Owner, Is.Not.Null.And.SameAs(mainPeer));
  }

  [Test]
  public void Given_a_control_When_a_file_dialog_is_shown_with_it_as_owner_Then_the_dialog_opens_over_its_form() {
    IWindowPeer? mainPeer = null;
    var (backend, _, _) = Running((_, main, button) => {
      mainPeer = main.WindowPeer;
      using var dialog = new OpenFileDialog();
      dialog.ShowDialog(button);
    });

    Assert.That(backend.LastFileDialog?.Owner, Is.Not.Null.And.SameAs(mainPeer));
  }

  [Test]
  public void Given_a_control_When_a_form_is_shown_with_it_as_owner_Then_its_form_becomes_the_owner() {
    var other = new Form();
    Form? owner = null;
    var (_, main, _) = Running((_, _, button) => {
      other.Show(button);
      owner = other.Owner;
      other.Close();
    });

    Assert.That(owner, Is.SameAs(main));
  }

  [Test]
  public void Given_a_form_When_it_is_shown_with_itself_as_owner_Then_it_throws() {
    var form = new Form();

    Assert.Throws<InvalidOperationException>(() => form.Show(form));
  }

  [Test]
  public void Given_an_unknown_handle_When_resolved_Then_there_is_no_owner()
    => Assert.That(new HandleWrapper(12345678).OwnerForm(), Is.Null);
}
